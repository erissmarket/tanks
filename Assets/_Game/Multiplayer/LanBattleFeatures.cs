using System;
using System.Collections.Generic;
using System.Linq;
using TankGame.Core;
using TankGame.Data;
using TankGame.Projectiles;
using TankGame.Presentation;
using TankGame.Tank;
using TankGame.Testing;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace TankGame.Multiplayer
{
    [Serializable] public sealed class FragmentView
    { public int id, weapon; public Vector2 position; public float rotation; public bool isFragment; }
    [Serializable] public sealed class ImpactView
    { public int id; public Vector2 position; public float radius; public int weapon; }
    [Serializable] public sealed class BattleFeatureState
    {
        public byte version=1;
        public ulong session,sequence;
        public int match,score0,score1,tank0,tank1,reason;
        public float reload0,reload1;
        public float remaining,shield0,shield1,maxShield0,maxShield1;
        public int[] ammo=new int[2 * WeaponCatalog.Count],items=new int[6];
        public FragmentView[] fragments=Array.Empty<FragmentView>();
        public ImpactView[] impacts=Array.Empty<ImpactView>();
        public bool IsValid()
        {
            return version==1&&session!=0&&sequence!=0&&match>=0&&score0>=0&&score1>=0&&tank0>=0&&tank0<3&&tank1>=0&&tank1<3
                &&reason>=0&&reason<=(int)MatchEndReason.Cancelled&&Finite(remaining)&&remaining>=0
                &&Finite(reload0)&&reload0>=0&&Finite(reload1)&&reload1>=0
                &&Finite(shield0)&&Finite(shield1)&&Finite(maxShield0)&&Finite(maxShield1)
                &&shield0>=0&&shield0<=maxShield0&&shield1>=0&&shield1<=maxShield1
                &&ammo!=null&&ammo.Length==2 * WeaponCatalog.Count&&ammo.All(x=>x>=-1&&x<=10000)
                &&items!=null&&items.Length==6&&items.All(x=>x>=0&&x<=1)
                &&fragments!=null&&fragments.Length<=32&&fragments.All(x=>x!=null&&Finite(x.position.x)&&Finite(x.position.y)&&Finite(x.rotation)&&WeaponCatalog.IsAvailable(x.weapon))
                &&fragments.Select(x=>x.id).Distinct().Count()==fragments.Length
                &&impacts!=null&&impacts.Length<=16&&impacts.All(x=>x!=null&&x.id>0&&Finite(x.position.x)&&Finite(x.position.y)&&Finite(x.radius)&&x.radius>=0&&WeaponCatalog.IsAvailable(x.weapon));
        }
        private static bool Finite(float value)=>float.IsFinite(value);
    }

    /// <summary>Bounded versioned host observations; fragments are renderers only on clients.</summary>
    public sealed class LanBattleFeatures : MonoBehaviour
    {
        public const string Message="TankGame.BattleFeatures.v1";
        private const int MaxPayload=8192;
        private LanGameplaySession lan;
        private BattleSession battle;
        private NetworkManager manager;
        private ulong sequence,observed;
        private int impactId,seenImpact,seenMatch=-1;
        private float next;
        private readonly List<ImpactView> impacts=new List<ImpactView>();
        private readonly Dictionary<int,GameObject> displays=new Dictionary<int,GameObject>();
        public BattleFeatureState Latest {get;private set;}
        public event Action<ImpactView> ImpactReceived;
        private void Awake()
        { battle=GetComponent<BattleSession>();lan=battle.Lan;ExplosionDamage.Detonated+=Impact; }
        private void Impact(Vector2 position,float radius,Projectile shell)
        {
            if(shell==null||shell.gameObject.scene!=gameObject.scene||!lan.Service.IsHost)return;
            int weapon=WeaponSlot(shell);
            impacts.Add(new ImpactView{id=++impactId,position=position,radius=radius,weapon=weapon});
            if(impacts.Count>16)impacts.RemoveAt(0);
        }
        private static int WeaponSlot(Projectile shell)
        {
            for (int i = 0; i < WeaponCatalog.Count; i++)
                if (WeaponCatalog.IsAvailable(i) && WeaponCatalog.Get(i).WeaponId == shell.Shot.VisualId) return i;
            return 0;
        }

        private void Update()
        {
            var current=lan.Service.IsRunning?lan.Service.NetworkManager:null;
            if(manager!=current){Unbind();manager=current;if(manager!=null&&manager.CustomMessagingManager!=null)manager.CustomMessagingManager.RegisterNamedMessageHandler(Message,Receive);}
            if(manager==null||!lan.Service.IsConnected||lan.Adapter.SessionAborted){ClearViews();Latest=null;return;}
            if(observed!=lan.Adapter.SessionToken)
            { observed=lan.Adapter.SessionToken;sequence=0;Latest=null;seenMatch=-1;seenImpact=0;impacts.Clear();impactId=0;ClearViews(); }
            if(!manager.IsHost||observed==0||Time.unscaledTime<next)return;
            next=Time.unscaledTime+.1f;
            var zero=GetComponent<BackendTestBootstrap>().PlayerAt(0);var one=GetComponent<BackendTestBootstrap>().PlayerAt(1);
            var h0=zero.GetComponent<HealthComponent>();var h1=one.GetComponent<HealthComponent>();
            var packet=new BattleFeatureState{session=observed,sequence=++sequence,match=battle.Flow.MatchNumber,
                score0=battle.Flow.GetScore(0),score1=battle.Flow.GetScore(1),remaining=battle.Flow.RemainingTurnSeconds,reason=(int)battle.Flow.EndReason,
                reload0=battle.Actions.ReloadRemaining(0),reload1=battle.Actions.ReloadRemaining(1),shield0=h0.CurrentShield,shield1=h1.CurrentShield,maxShield0=h0.MaxShield,maxShield1=h1.MaxShield,
                tank0=zero.GetComponent<TankLoadout>()?.CatalogIndex??1,tank1=one.GetComponent<TankLoadout>()?.CatalogIndex??1,impacts=impacts.ToArray()};
            for(int i=0;i<2;i++)
            {
                for(int j=0;j<WeaponCatalog.Count;j++)packet.ammo[i*WeaponCatalog.Count+j]=battle.Actions.GetAmmunition(i,j);
                for(int j=0;j<3;j++)packet.items[i*3+j]=battle.Actions.GetItemCount(i,(BattleItem)j);
            }
            packet.fragments=FindObjectsByType<Projectile>().Where(x=>x.gameObject.scene==gameObject.scene&&x.IsInitialized&&!x.IsFinished&&(x.IsFragment||battle.Flow.IsRealTime))
                .Take(32).Select(x=>new FragmentView{id=x.PresentationId,weapon=x.IsFragment?0:WeaponSlot(x),isFragment=x.IsFragment,position=x.transform.position,rotation=x.transform.eulerAngles.z}).ToArray();
            Latest=packet;
            string json=JsonUtility.ToJson(packet);
            using(var writer=new FastBufferWriter(MaxPayload,Allocator.Temp))
            {
                writer.WriteValueSafe(json);
                foreach(ulong id in manager.ConnectedClientsIds)if(id!=manager.LocalClientId)
                    manager.CustomMessagingManager.SendNamedMessage(Message,id,writer,NetworkDelivery.ReliableFragmentedSequenced);
            }
        }
        private void Receive(ulong sender,FastBufferReader reader)
        {
            if(manager==null||manager.IsServer||sender!=NetworkManager.ServerClientId||!lan.Service.IsConnected||lan.Adapter.SessionAborted
                ||reader.Length-reader.Position<4||reader.Length-reader.Position>MaxPayload)return;
            BattleFeatureState packet;
            try {reader.ReadValueSafe(out string json);packet=JsonUtility.FromJson<BattleFeatureState>(json);}
            catch(Exception error) when(error is ArgumentException||error is OverflowException||error is IndexOutOfRangeException){return;}
            if(packet==null||!packet.IsValid()||packet.session!=lan.Adapter.SessionToken
                ||(Latest!=null&&Latest.session==packet.session&&packet.sequence<=Latest.sequence))return;
            bool first=Latest==null||seenMatch!=packet.match;
            if(first){ClearViews();seenImpact=packet.impacts.Length>0?packet.impacts.Max(x=>x.id):0;seenMatch=packet.match;}
            Latest=packet;
            foreach(var root in new[]{GetComponent<BackendTestBootstrap>().PlayerAt(0),GetComponent<BackendTestBootstrap>().PlayerAt(1)})
            {
                int i=root==GetComponent<BackendTestBootstrap>().PlayerAt(0)?0:1;
                var view=root.GetComponent<TankLoadout>()??root.gameObject.AddComponent<TankLoadout>();
                view.ApplyVisual(BattleCatalog.Tank(i==0?packet.tank0:packet.tank1),i==1);
            }
            foreach(var effect in packet.impacts)if(effect.id>seenImpact){seenImpact=effect.id;ImpactReceived?.Invoke(effect);}
            var ids=new HashSet<int>();
            foreach(var fragment in packet.fragments)
            {
                ids.Add(fragment.id);
                if(!displays.TryGetValue(fragment.id,out var display)||display==null)
                {
                    display=new GameObject("Authoritative fragment display");display.transform.SetParent(transform,false);
                    var prefab = WeaponCatalog.Get(fragment.weapon).ProjectilePrefab;
                    var presentation = prefab.GetComponent<ProjectilePresentation>();
                    var source = presentation != null && presentation.Visual != null
                        ? presentation.Visual.GetComponent<SpriteRenderer>() : prefab.GetComponentInChildren<SpriteRenderer>();
                    var renderer=display.AddComponent<SpriteRenderer>();renderer.sprite=source.sprite;renderer.sharedMaterial=source.sharedMaterial;renderer.sortingOrder=30;
                    display.transform.localScale=Vector3.one*ProjectilePresentation.DisplayScale(source, fragment.isFragment);displays[fragment.id]=display;
                }
                display.transform.SetPositionAndRotation(fragment.position,Quaternion.Euler(0,0,fragment.rotation));
            }
            foreach(int id in displays.Keys.ToArray())if(!ids.Contains(id)){Destroy(displays[id]);displays.Remove(id);}
        }
        private void ClearViews(){foreach(var item in displays.Values)if(item!=null)Destroy(item);displays.Clear();}
        private void Unbind(){if(manager!=null&&manager.CustomMessagingManager!=null)manager.CustomMessagingManager.UnregisterNamedMessageHandler(Message);manager=null;ClearViews();}
        private void OnDestroy(){ExplosionDamage.Detonated-=Impact;Unbind();}
    }
}
