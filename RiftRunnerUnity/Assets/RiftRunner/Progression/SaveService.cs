// ============================================================================
// RiftRunner — Progression / SaveService.cs
// JSON-backed persistence. The single source of truth for SaveData. Writes to
// Application.persistentDataPath and mirrors to PlayerPrefs for resilience.
// Owner: Dev 4 (Progression). Namespace: RiftRunner.Progression.
// ============================================================================
using System;
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.Progression
{
    public sealed class SaveService : ISaveService
    {
        private SaveData _data = new SaveData();

        public SaveData Data => _data;

        private static string FilePath => Application.persistentDataPath + "/" + Constants.SaveFileName;

        public void Load()
        {
            // 1) Try the JSON file on disk.
            try
            {
                string path = FilePath;
                if (System.IO.File.Exists(path))
                {
                    string json = System.IO.File.ReadAllText(path);
                    if (!string.IsNullOrEmpty(json))
                    {
                        var parsed = JsonUtility.FromJson<SaveData>(json);
                        if (parsed != null) { _data = Sanitize(parsed); return; }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveService] File load failed, falling back to PlayerPrefs: " + e.Message);
            }

            // 2) Fall back to PlayerPrefs.
            try
            {
                if (PlayerPrefs.HasKey(Constants.PlayerPrefsKey))
                {
                    string json = PlayerPrefs.GetString(Constants.PlayerPrefsKey, null);
                    if (!string.IsNullOrEmpty(json))
                    {
                        var parsed = JsonUtility.FromJson<SaveData>(json);
                        if (parsed != null) { _data = Sanitize(parsed); return; }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveService] PlayerPrefs load failed, starting fresh: " + e.Message);
            }

            // 3) Nothing usable — start fresh.
            _data = new SaveData();
        }

        public void Save()
        {
            string json;
            try
            {
                json = JsonUtility.ToJson(_data);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveService] Serialization failed, skipping save: " + e.Message);
                return;
            }

            // Write to disk.
            try
            {
                System.IO.File.WriteAllText(FilePath, json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveService] File write failed: " + e.Message);
            }

            // Mirror to PlayerPrefs.
            try
            {
                PlayerPrefs.SetString(Constants.PlayerPrefsKey, json);
                PlayerPrefs.Save();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveService] PlayerPrefs write failed: " + e.Message);
            }
        }

        public void ApplyRunResult(in RunResult result)
        {
            // The single authority for best / lifetime stats / shard banking.
            // Does NOT write to disk — the caller invokes Save() afterwards.
            if (result.Score > _data.BestScore) _data.BestScore = result.Score;
            _data.LifetimeRuns++;
            _data.LifetimeShards += result.Shards;
            _data.ShardBank += result.Shards;
            if (result.BestCombo > _data.BestCombo) _data.BestCombo = result.BestCombo;
            _data.LifetimeDistance += result.Distance;
        }

        // Guard against null collections deserialized from older/partial saves.
        private static SaveData Sanitize(SaveData d)
        {
            if (d.OwnedCosmetics == null) d.OwnedCosmetics = new System.Collections.Generic.List<string>();
            if (d.EquippedCosmetics == null) d.EquippedCosmetics = new System.Collections.Generic.List<string>();
            if (d.Leaderboard == null) d.Leaderboard = new System.Collections.Generic.List<int>();
            if (d.Daily == null) d.Daily = new DailyChallenge();
            return d;
        }
    }
}
