using System;
using System.IO;
using UnityEngine;

namespace TankGame.Core
{
    public sealed class ProgressionController : MonoBehaviour
    {
        private ProgressStore store;
        private string matchId;
        private MatchResult pending;
        private MatchEndReason reason;
        private int score;
        private bool unsettled;
        public int LastReward { get; private set; }
        public bool RewardSaved { get; private set; }
        public ProgressStore Store => store ?? (store = new ProgressStore(SavePath(), BattleCatalog.Economy));
        public static string SavePath()
        {
#if UNITY_EDITOR
            string test = UnityEditor.SessionState.GetString("TankGame.Progression.TestPath", "");
            if (!string.IsNullOrEmpty(test)) return test;
#endif
#if DEVELOPMENT_BUILD
            var args=Environment.GetCommandLineArgs();
            int at=Array.IndexOf(args,"-audit-dir"), role=Array.IndexOf(args,"-phase11c");
            if(at>=0&&at+1<args.Length&&role>=0&&role+1<args.Length)
                return Path.Combine(args[at+1],args[role+1]+"-test-progress.json");
#endif
            // Separate namespace: never overwrite the teammate's offline save schema.
            return Path.Combine(Application.persistentDataPath,"backend-progress-v1.json");
        }
        public bool BeginBattle()
        {
            if (!RetrySettlement()) return false;
            matchId = Store.BeginMatch(); LastReward = 0; RewardSaved = false;
            return !string.IsNullOrEmpty(matchId);
        }
        public bool Settle(MatchResult result, MatchEndReason endReason, int points, int localPlayer)
        {
            if (string.IsNullOrEmpty(matchId)) return true;
            pending = result == null || result.IsDraw ? result : new MatchResult(
                result.WinnerPlayerIndex == localPlayer ? 0 : 1, result.WinnerPlayerIndex == localPlayer ? 1 : 0);
            reason = endReason; score = points; unsettled = true;
            return RetrySettlement();
        }
        public bool RetrySettlement()
        {
            if (!unsettled) return true;
            if (!Store.CompleteMatch(matchId,pending,reason,score,out int reward)) return false;
            LastReward = reward; RewardSaved = true; unsettled = false; matchId = null;
            return true;
        }
        public bool ToggleSound()
        {
            bool enabled = !Store.SoundEnabled;
            if (!Store.SetSound(enabled)) return false;
            AudioListener.volume = enabled ? 1 : 0; return true;
        }
    }
}
