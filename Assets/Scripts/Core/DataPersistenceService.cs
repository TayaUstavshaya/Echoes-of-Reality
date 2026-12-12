using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.XR.ARSubsystems;

namespace EchoesOfReality.Core
{
    /// <summary>
    /// Persistent player statistics and audio/visual settings stored as JSON.
    /// </summary>
    [Serializable]
    public struct PlayerStats
    {
        public int bestScore;
        public int maxWave;
        public float bgmVolume;
        public float sfxVolume;
        public float laserIntensity;
        public string languageCode;
        public Dictionary<int, float> bestTimeSeconds;

        /// <summary>
        /// Creates a <see cref="PlayerStats"/> instance populated with default settings.
        /// </summary>
        public static PlayerStats CreateDefault()
        {
            return new PlayerStats
            {
                bestScore = 0,
                maxWave = 1,
                bgmVolume = 0.7f,
                sfxVolume = 0.85f,
                laserIntensity = 1.0f,
                languageCode = "en",
                bestTimeSeconds = new Dictionary<int, float>()
            };
        }
    }

    /// <summary>
    /// Persistent spatial pose and anchor GUID for the holographic weapon arsenal stand.
    /// </summary>
    [Serializable]
    public struct ArsenalStandPose
    {
        public bool hasPose;
        public int layoutVersion;
        public float posX;
        public float posY;
        public float posZ;
        public float rotX;
        public float rotY;
        public float rotZ;
        public float rotW;
        public string anchorGuid;

        public Pose ToUnityPose()
        {
            return new Pose(
                new Vector3(posX, posY, posZ),
                new Quaternion(rotX, rotY, rotZ, rotW));
        }

        public static ArsenalStandPose FromUnityPose(Pose pose, string guid = "")
        {
            return new ArsenalStandPose
            {
                hasPose = true,
                layoutVersion = 4,
                posX = pose.position.x,
                posY = pose.position.y,
                posZ = pose.position.z,
                rotX = pose.rotation.x,
                rotY = pose.rotation.y,
                rotZ = pose.rotation.z,
                rotW = pose.rotation.w,
                anchorGuid = guid ?? string.Empty
            };
        }
    }

    /// <summary>
    /// Pure C# persistence service handling JSON serialization for spatial anchor IDs and player stats.
    /// </summary>
    public sealed class DataPersistenceService
    {
        private const string AnchorIdsFileName = "SavedAnchorIds.json";
        private const string PlayerStatsFileName = "PlayerStats.json";
        private const string ArsenalPoseFileName = "ArsenalStandPose.json";

        private readonly string _anchorIdsPath;
        private readonly string _playerStatsPath;
        private readonly string _arsenalPosePath;
        private readonly JsonSerializerSettings _jsonSettings;

        /// <summary>
        /// Initializes a new instance of <see cref="DataPersistenceService"/> using the specified root directory.
        /// </summary>
        /// <param name="persistentDataDirectory">Base directory for saved JSON files. Defaults to <see cref="Application.persistentDataPath"/>.</param>
        public DataPersistenceService(string persistentDataDirectory = null)
        {
            string baseDir = string.IsNullOrEmpty(persistentDataDirectory)
                ? Application.persistentDataPath
                : persistentDataDirectory;

            _anchorIdsPath = Path.Combine(baseDir, AnchorIdsFileName);
            _playerStatsPath = Path.Combine(baseDir, PlayerStatsFileName);
            _arsenalPosePath = Path.Combine(baseDir, ArsenalPoseFileName);

            _jsonSettings = new JsonSerializerSettings
            {
                Formatting = Formatting.Indented,
                Converters = new List<JsonConverter> { new SerializableGuidConverter() }
            };
        }

        /// <summary>
        /// Asynchronously saves the set of spatial anchor GUIDs to SavedAnchorIds.json.
        /// </summary>
        /// <param name="anchorIds">Set of anchor GUIDs to persist.</param>
        /// <param name="cancellationToken">Optional cancellation token.</param>
        public async Task SaveAnchorIdsAsync(HashSet<SerializableGuid> anchorIds, CancellationToken cancellationToken = default)
        {
            if (anchorIds == null)
            {
                anchorIds = new HashSet<SerializableGuid>();
            }

            string json = JsonConvert.SerializeObject(anchorIds, _jsonSettings);
            await WriteAllTextAsync(_anchorIdsPath, json, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously loads saved spatial anchor GUIDs from SavedAnchorIds.json.
        /// </summary>
        /// <param name="cancellationToken">Optional cancellation token.</param>
        /// <returns>A set of loaded <see cref="SerializableGuid"/> values, or an empty set if none exist.</returns>
        public async Task<HashSet<SerializableGuid>> LoadAnchorIdsAsync(CancellationToken cancellationToken = default)
        {
            if (!File.Exists(_anchorIdsPath))
            {
                return new HashSet<SerializableGuid>();
            }

            try
            {
                string json = await ReadAllTextAsync(_anchorIdsPath, cancellationToken).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return new HashSet<SerializableGuid>();
                }

                var loaded = JsonConvert.DeserializeObject<HashSet<SerializableGuid>>(json, _jsonSettings);
                return loaded ?? new HashSet<SerializableGuid>();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[DataPersistenceService] Failed to load anchor IDs: {ex.Message}");
                return new HashSet<SerializableGuid>();
            }
        }

        /// <summary>
        /// Asynchronously removes a single anchor GUID from SavedAnchorIds.json.
        /// </summary>
        /// <param name="anchorId">Anchor GUID to remove.</param>
        /// <param name="cancellationToken">Optional cancellation token.</param>
        public async Task DeleteAnchorIdAsync(SerializableGuid anchorId, CancellationToken cancellationToken = default)
        {
            HashSet<SerializableGuid> current = await LoadAnchorIdsAsync(cancellationToken).ConfigureAwait(false);
            if (current.Remove(anchorId))
            {
                await SaveAnchorIdsAsync(current, cancellationToken).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Asynchronously deletes SavedAnchorIds.json from disk.
        /// </summary>
        public Task ClearAnchorIdsAsync()
        {
            return Task.Run(() =>
            {
                if (File.Exists(_anchorIdsPath))
                {
                    File.Delete(_anchorIdsPath);
                }
            });
        }

        /// <summary>
        /// Saves player statistics and settings synchronously to PlayerStats.json.
        /// </summary>
        /// <param name="stats">Statistics structure to persist.</param>
        public void SaveStats(PlayerStats stats)
        {
            try
            {
                EnsureDirectoryExists(_playerStatsPath);
                string json = JsonConvert.SerializeObject(stats, _jsonSettings);
                File.WriteAllText(_playerStatsPath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[DataPersistenceService] Failed to save PlayerStats: {ex.Message}");
            }
        }

        /// <summary>
        /// Loads player statistics and settings from PlayerStats.json, or returns defaults if not found.
        /// </summary>
        /// <returns>Loaded or default <see cref="PlayerStats"/>.</returns>
        public PlayerStats LoadStats()
        {
            if (!File.Exists(_playerStatsPath))
            {
                return PlayerStats.CreateDefault();
            }

            try
            {
                string json = File.ReadAllText(_playerStatsPath);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return PlayerStats.CreateDefault();
                }

                PlayerStats loaded = JsonConvert.DeserializeObject<PlayerStats>(json, _jsonSettings);
                if (loaded.bgmVolume <= 0f && loaded.sfxVolume <= 0f && loaded.laserIntensity <= 0f && loaded.maxWave == 0)
                {
                    return PlayerStats.CreateDefault();
                }

                if (loaded.bestTimeSeconds == null)
                {
                    loaded.bestTimeSeconds = new Dictionary<int, float>();
                }

                if (string.IsNullOrEmpty(loaded.languageCode))
                {
                    loaded.languageCode = "en";
                }

                return loaded;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[DataPersistenceService] Failed to load PlayerStats: {ex.Message}");
                return PlayerStats.CreateDefault();
            }
        }

        private static void EnsureDirectoryExists(string filePath)
        {
            string dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }

        /// <summary>
        /// Asynchronously saves the weapon arsenal stand pose to ArsenalStandPose.json.
        /// </summary>
        public async Task SaveArsenalStandPoseAsync(ArsenalStandPose pose, CancellationToken cancellationToken = default)
        {
            string json = JsonConvert.SerializeObject(pose, _jsonSettings);
            await WriteAllTextAsync(_arsenalPosePath, json, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously loads the weapon arsenal stand pose from ArsenalStandPose.json.
        /// </summary>
        public async Task<ArsenalStandPose> LoadArsenalStandPoseAsync(CancellationToken cancellationToken = default)
        {
            if (!File.Exists(_arsenalPosePath))
            {
                return default;
            }

            try
            {
                string json = await ReadAllTextAsync(_arsenalPosePath, cancellationToken).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return default;
                }

                return JsonConvert.DeserializeObject<ArsenalStandPose>(json, _jsonSettings);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[DataPersistenceService] Failed to load arsenal stand pose: {ex.Message}");
                return default;
            }
        }

        private static async Task WriteAllTextAsync(string path, string content, CancellationToken cancellationToken)
        {
            EnsureDirectoryExists(path);
            using (var writer = new StreamWriter(path, false))
            {
                cancellationToken.ThrowIfCancellationRequested();
                await writer.WriteAsync(content).ConfigureAwait(false);
            }
        }

        private static async Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken)
        {
            using (var reader = new StreamReader(path))
            {
                cancellationToken.ThrowIfCancellationRequested();
                return await reader.ReadToEndAsync().ConfigureAwait(false);
            }
        }

        private sealed class SerializableGuidConverter : JsonConverter<SerializableGuid>
        {
            public override void WriteJson(JsonWriter writer, SerializableGuid value, JsonSerializer serializer)
            {
                writer.WriteValue(value.guid.ToString("D"));
            }

            public override SerializableGuid ReadJson(
                JsonReader reader,
                Type objectType,
                SerializableGuid existingValue,
                bool hasExistingValue,
                JsonSerializer serializer)
            {
                if (reader.TokenType == JsonToken.String && reader.Value is string str && Guid.TryParse(str, out Guid parsed))
                {
                    byte[] bytes = parsed.ToByteArray();
                    ulong low = BitConverter.ToUInt64(bytes, 0);
                    ulong high = BitConverter.ToUInt64(bytes, 8);
                    return new SerializableGuid(low, high);
                }

                return SerializableGuid.empty;
            }
        }
    }
}
