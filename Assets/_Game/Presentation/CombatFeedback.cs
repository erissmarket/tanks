using System.Collections.Generic;
using TankGame.Core;
using TankGame.Data;
using TankGame.Multiplayer;
using TankGame.Projectiles;
using TankGame.Testing;
using UnityEngine;

namespace TankGame.Presentation
{
    /// <summary>Scene-owned visual/audio observers; never applies damage or moves gameplay objects.</summary>
    public sealed class CombatFeedback : MonoBehaviour
    {
        private sealed class Ring { public LineRenderer line; public float born,life,radius; public Color color; }
        private sealed class Label { public Vector3 position;public string text;public float born; }
        private sealed class ImpactParticle
        {
            public SpriteRenderer Renderer;
            public Vector2 Velocity;
            public float Age, Lifetime, Size;
            public bool Smoke;
            public Color Color;
        }
        private readonly List<ImpactParticle> impactParticles = new List<ImpactParticle>();
        private Sprite impactSprite;
        private Texture2D impactTexture;
        private readonly List<Ring> rings=new List<Ring>();
        private readonly List<Label> labels=new List<Label>();
        private readonly LineRenderer[] shields=new LineRenderer[2];
        private readonly float[] oldHealth={-1,-1},oldShield={-1,-1};
        private FeedbackAudio audioFx;
        private Material material;
        private BattleSession battle;
        private BattlefieldLighting lighting;
        private LanBattleFeatures network;
        private int match=-1;
        private readonly Vector3[] previousPosition=new Vector3[2];
        private void Awake()
        {
            battle=GetComponent<BattleSession>();audioFx=gameObject.AddComponent<FeedbackAudio>();
            lighting = gameObject.AddComponent<BattlefieldLighting>();
            lighting.Initialize(battle, GetComponent<BackendTestBootstrap>());
            var source=GetComponent<BackendTestBootstrap>().PlayerAt(0).GetComponentInChildren<SpriteRenderer>();
            material=new Material(source.sharedMaterial);
            for(int i=0;i<2;i++)shields[i]=Line("Shield "+i,new Color(.2f,.8f,1),.035f);
            Projectile.Spawned+=Spawn;ExplosionDamage.Detonated+=Detonated;
        }
        private LineRenderer Line(string name,Color color,float width)
        {
            var child=new GameObject(name);child.transform.SetParent(transform,false);
            var line=child.AddComponent<LineRenderer>();line.sharedMaterial=material;line.useWorldSpace=true;line.loop=true;
            line.positionCount=33;line.widthMultiplier=width;line.startColor=line.endColor=color;line.sortingOrder=100;return line;
        }
        private void Spawn(Projectile projectile)
        {
            if(projectile.gameObject.scene!=gameObject.scene)return;
            var style=FeedbackStyle.For(projectile.Shot.VisualId);
            if(!projectile.IsFragment)audioFx.Play("launch"+style.Pitch,style.Pitch,.12f,.16f,true);
            var trail=projectile.gameObject.AddComponent<TrailRenderer>();trail.sharedMaterial=material;
            trail.time=style.Trail;trail.startWidth=style.Width;trail.endWidth=0;trail.startColor=style.Color;trail.endColor=new Color(style.Color.r,style.Color.g,style.Color.b,0);trail.sortingOrder=25;
        }
        private void Detonated(Vector2 position,float radius,Projectile shell)
        {if(shell!=null&&shell.gameObject.scene==gameObject.scene)Impact(position,radius,shell.Shot.VisualId);}
        private void RemoteImpact(ImpactView impact)
        {
            var weapon = WeaponCatalog.Get(impact.weapon);
            if (battle.Lan.Adapter.IsLiveBattle)
                weapon.ProjectilePrefab.GetComponent<ProjectilePresentation>()?.ShowExplosion(impact.position, impact.radius);
            Impact(impact.position, impact.radius, weapon.WeaponId);
        }
        private void Impact(Vector2 position,float radius,string id)
        {
            if(radius<=0)return;var style=FeedbackStyle.For(id);audioFx.Impact(style);
            AddRing(position,Mathf.Clamp(radius,.15f,3),style.Color,.4f);
            lighting.PresentImpact(position, radius, style);
            EmitDebris(position, radius, style.Color);
        }
        private void EmitDebris(Vector2 position, float radius, Color tint)
        {
            if (impactSprite == null)
            {
                impactTexture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                var pixels = new Color[32 * 32];
                for (int i = 0; i < pixels.Length; i++)
                {
                    float distance = new Vector2(i % 32 - 15.5f, i / 32 - 15.5f).magnitude / 15.5f;
                    pixels[i] = new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - distance), .8f));
                }
                impactTexture.SetPixels(pixels);
                impactTexture.Apply(false, true);
                impactSprite = Sprite.Create(impactTexture, new Rect(0, 0, 32, 32), Vector2.one * .5f, 32f);
            }

            float magnitude = Mathf.Clamp(radius, .5f, 3f);
            for (int i = 0; i < 14 && impactParticles.Count < 112; i++)
            {
                bool smoke = i >= 9;
                float angle = Random.Range(.15f, Mathf.PI - .15f);
                var view = new GameObject(smoke ? "Blast smoke" : "Blast debris").AddComponent<SpriteRenderer>();
                view.transform.SetParent(transform, false);
                view.transform.position = position;
                view.sprite = impactSprite;
                view.sortingOrder = smoke ? 91 : 92;
                var color = smoke ? new Color(.23f, .20f, .18f, .60f) : Color.Lerp(new Color(1f, .63f, .2f), tint, .25f);
                view.color = color;
                impactParticles.Add(new ImpactParticle
                {
                    Renderer = view,
                    Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (smoke ? Random.Range(.55f, 1.8f) : Random.Range(3f, 7f)),
                    Lifetime = smoke ? Random.Range(.7f, 1.25f) : Random.Range(.25f, .60f),
                    Size = (smoke ? .55f : .16f) * Mathf.Sqrt(magnitude),
                    Smoke = smoke,
                    Color = color
                });
            }
        }

        private void UpdateDebris(float dt)
        {
            for (int i = impactParticles.Count - 1; i >= 0; i--)
            {
                var particle = impactParticles[i];
                particle.Age += dt;
                if (particle.Age >= particle.Lifetime)
                {
                    Destroy(particle.Renderer.gameObject);
                    impactParticles.RemoveAt(i);
                    continue;
                }
                float progress = particle.Age / particle.Lifetime;
                particle.Velocity += Vector2.up * (particle.Smoke ? .13f : -13f) * dt;
                particle.Renderer.transform.position += (Vector3)(particle.Velocity * dt);
                particle.Renderer.transform.localScale = Vector3.one * particle.Size
                    * (particle.Smoke ? Mathf.Lerp(.5f, 2.5f, progress) : 1);
                var color = particle.Color;
                color.a *= 1f - progress;
                particle.Renderer.color = color;
            }
        }

        private void AddRing(Vector2 position,float radius,Color color,float life)
        {
            if(rings.Count>=32){Destroy(rings[0].line.gameObject);rings.RemoveAt(0);}
            var line=Line("Impact feedback",color,.055f);line.transform.position=position;
            rings.Add(new Ring{line=line,born=Time.time,life=life,radius=radius,color=color});
        }
        private static void Circle(LineRenderer line,Vector3 center,float radius)
        {for(int j=0;j<33;j++){float angle=j*Mathf.PI*2/32;line.SetPosition(j,center+new Vector3(Mathf.Cos(angle)*radius,Mathf.Sin(angle)*radius*.65f,-.1f));}}
        private void LateUpdate()
        {
            UpdateDebris(Time.deltaTime);
            if(network==null){network=GetComponent<LanBattleFeatures>();if(network!=null)network.ImpactReceived+=RemoteImpact;}
            bool client=battle.Lan!=null&&!battle.Lan.Service.IsHost;
            var observed=network!=null?network.Latest:null;
            int number=client&&observed!=null?observed.match:battle.Flow.MatchNumber;
            if(match!=number){match=number;oldHealth[0]=oldHealth[1]=oldShield[0]=oldShield[1]=-1;labels.Clear();}
            bool moving=false;
            for(int i=0;i<2;i++)
            {
                var tank=GetComponent<BackendTestBootstrap>().PlayerAt(i);var health=tank.GetComponent<HealthComponent>();
                float hp=health.CurrentHealth,shield=health.CurrentShield;
                if(client)
                {
                    if(observed==null||battle.Lan.Stream.Latest==null){shields[i].enabled=false;continue;}
                    hp=i==0?battle.Lan.Stream.Latest.PlayerZero.Health:battle.Lan.Stream.Latest.PlayerOne.Health;
                    shield=i==0?observed.shield0:observed.shield1;
                }
                if(oldHealth[i]>=0&&(hp<oldHealth[i]-.01f||shield<oldShield[i]-.01f))
                {
                    if(labels.Count>=6)labels.RemoveAt(0);
                    labels.Add(new Label{position=tank.transform.position+Vector3.up*1.4f,born=Time.time,
                        text=$"-{Mathf.Max(0,oldHealth[i]-hp):0.#} HP / -{Mathf.Max(0,oldShield[i]-shield):0.#} SH"});
                    if(shield<oldShield[i]){AddRing(tank.transform.position,1,Color.cyan,.3f);audioFx.Play(shield<=0?"shield-break":"shield-hit",shield<=0?140:520,.15f,.14f,true);}
                }
                oldHealth[i]=hp;oldShield[i]=shield;shields[i].enabled=shield>0&&hp>0;
                if (shields[i].enabled)
                {
                    float size = Mathf.Abs(tank.transform.lossyScale.x) / .9f;
                    Circle(shields[i], tank.transform.position + Vector3.up * (.2f * size), .85f * size);
                }
                moving|=Mathf.Abs(tank.transform.position.x-previousPosition[i].x)>.001f;previousPosition[i]=tank.transform.position;
            }
            audioFx.SetEngine(moving,battle.Flow.IsPaused);
            for(int i=rings.Count-1;i>=0;i--)
            {
                var ring=rings[i];float age=(Time.time-ring.born)/ring.life;
                if(age>=1){Destroy(ring.line.gameObject);rings.RemoveAt(i);continue;}
                Circle(ring.line,ring.line.transform.position,ring.radius*Mathf.Lerp(.15f,1,age));
                var color=ring.color;color.a=1-age;ring.line.startColor=ring.line.endColor=color;
            }
            labels.RemoveAll(x=>Time.time-x.born>1);
        }
        private void OnGUI()
        {
            var camera=Camera.main;if(camera==null)return;
            var style=new GUIStyle(GUI.skin.label){fontSize=Mathf.Max(16,Screen.height/32),alignment=TextAnchor.MiddleCenter};
            foreach(var label in labels)
            {
                var point=camera.WorldToScreenPoint(label.position+Vector3.up*(Time.time-label.born)*.4f);
                var rect=new Rect(point.x-170,Screen.height-point.y,340,45);
                style.normal.textColor=Color.black;GUI.Label(new Rect(rect.x+2,rect.y+2,rect.width,rect.height),label.text,style);
                style.normal.textColor=Color.white;GUI.Label(rect,label.text,style);
            }
        }
        private void OnDestroy()
        {Projectile.Spawned-=Spawn;ExplosionDamage.Detonated-=Detonated;if(network!=null)network.ImpactReceived-=RemoteImpact;if(material!=null)Destroy(material);if(impactSprite!=null)Destroy(impactSprite);if(impactTexture!=null)Destroy(impactTexture);}
    }
}
