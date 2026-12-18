using System.Text.Json.Serialization;

/// <summary>Provides save metadata at compile time for Native AOT builds.</summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(System.Collections.Generic.Dictionary<string, bool>), TypeInfoPropertyName = "BestiaryEntries")]
[JsonSerializable(typeof(SaveGame))]
[JsonSerializable(typeof(WorldItemSaveData))]
[JsonSerializable(typeof(HealthOverTime.SaveData), TypeInfoPropertyName = "HealthOverTimeSaveData")]
[JsonSerializable(typeof(StatChange.SaveData), TypeInfoPropertyName = "StatChangeSaveData")]
[JsonSerializable(typeof(StateEffect.SaveData), TypeInfoPropertyName = "StateEffectSaveData")]
[JsonSerializable(typeof(LookOnlyEffect.SaveData), TypeInfoPropertyName = "LookOnlySaveData")]
internal partial class SaveJsonContext : JsonSerializerContext
{
}