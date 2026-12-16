using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CultivationGame.Data;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using CultivationGame.Systems;

namespace CultivationGame.Persistence
{
    /// <summary>
    /// The on-disk contract is a dictionary of independently versioned blocks.
    /// SaveData is the working set shared by loaded and unloaded scenes. Its fields
    /// retain the original Unity serializer semantics (including null / empty lists).
    /// </summary>
    public static class SaveArchive
    {
        private const int Version = 1;

        private static readonly Dictionary<string, string[]> Groups = new()
        {
            ["session"] = new[] { "savedAtUtcTicks", "playTimeSeconds", "realmName", "currentScene" },
            ["player"] = new[]
            {
                "currentQi", "maxQi", "meridianBonus", "factoryTripped", "currentRealmIndex", "currentHealth", "maxHealth",
                "positionX", "positionY", "positionZ", "rotationY", "inventoryEntries", "hotbarMachineIds"
            },
            ["progress"] = new[]
            {
                "objectiveProgress", "journey", "workshop", "pillBuffs", "pillTolerance", "foundRecipeIds"
            },
            ["world"] = new[] { "collectedEssenceIds", "spawnerEntries", "oreVeinEntries" },
            ["travel"] = new[]
            {
                "returnScene", "returnPositionX", "returnPositionY", "returnPositionZ",
                "returnRotationY", "realmBiome", "realmSeed"
            },
            ["factory"] = new[] { "buildingEntries", "pipeConnections", "machineInventories" }
        };

        public static string Write(SaveData data)
        {
            SaveSystem.Validate(data);
            var fields = Parse(JsonUtility.ToJson(data));
            fields.Remove("schemaVersion");
            var blocks = new JObject();
            foreach (var group in Groups)
            {
                var section = new JObject();
                foreach (string field in group.Value)
                {
                    if (!fields.TryGetValue(field, out var value)) throw new InvalidDataException(field);
                    section.Add(field, value);
                    fields.Remove(field);
                }
                blocks.Add(group.Key, new JObject { ["version"] = Version, ["data"] = section });
            }
            if (fields.Count != 0) throw new InvalidDataException("Unassigned save field " + fields.Properties().First().Name);
            return new JObject
            {
                ["schemaVersion"] = SaveData.CurrentVersion,
                ["blocks"] = blocks
            }.ToString(Formatting.Indented);
        }

        private static JObject Parse(string text)
        {
            using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };
            var obj = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            if (reader.Read()) throw new InvalidDataException("Unexpected trailing content.");
            return obj;
        }

        public static SaveData Read(string text)
        {
            var root = Parse(text);
            int schema = root.Value<int?>("schemaVersion") ?? 0;
            if (schema < 0 || schema > SaveData.CurrentVersion) throw new NotSupportedException("Unsupported save format.");
            if (schema == SaveData.CurrentVersion)
            {
                if (root["blocks"] is not JObject blocks || blocks.Count != Groups.Count)
                    throw new InvalidDataException("Missing or unknown save blocks.");
                var fields = new JObject { ["schemaVersion"] = schema };
                foreach (var group in Groups)
                {
                    if (blocks[group.Key] is not JObject block || block.Value<int?>("version") != Version)
                        throw new NotSupportedException("Missing or unsupported block " + group.Key);
                    if (block["data"] is not JObject section || section.Count != group.Value.Length)
                        throw new InvalidDataException("Invalid block " + group.Key);
                    foreach (string field in group.Value)
                    {
                        if (!section.TryGetValue(field, out var value)) throw new InvalidDataException(field);
                        fields.Add(field, value);
                    }
                }
                text = fields.ToString(Formatting.None);
            }
            else if (root.ContainsKey("blocks") || root.Count == 0)
                throw new InvalidDataException("Unrecognized save.");
            // Existing flat files stay untouched until the next regular save.
            var result = JsonUtility.FromJson<SaveData>(text);
            SaveSystem.Validate(result);
            return result;
        }
    }
}
