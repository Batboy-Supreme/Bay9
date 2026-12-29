using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Versions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MW5ModScanner;

internal sealed class CatalogEntry
{
    public string ItemId { get; set; } = "";
    public string Category { get; set; } = "";
    public string AssetType { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Description { get; set; } = "";
    public string SourceMod { get; set; } = "";
    public string AssetPath { get; set; } = "";
    public Dictionary<string, string> Stats { get; set; } = new();
}

internal sealed class SourceFingerprint
{
    public string FileSet { get; set; } = "";
    public int PakCount { get; set; }
    public long TotalBytes { get; set; }
    public long LatestWriteTicks { get; set; }

    public bool Matches(SourceFingerprint? other) =>
        other != null && FileSet.Length > 0 && FileSet == other.FileSet && PakCount == other.PakCount && TotalBytes == other.TotalBytes && LatestWriteTicks == other.LatestWriteTicks;
}

internal sealed class AuditSampleEntry
{
    public CatalogEntry Entry { get; set; } = new();
    public List<string> RawPropertyKeys { get; set; } = new();
}

internal sealed class ScanRequest
{
    public string Platform { get; set; } = "Custom";
    public string GameDir { get; set; } = "";
    public string ModsDir { get; set; } = "";
    public string ExtraModsDir { get; set; } = "";
    public bool IncludeBasePaks { get; set; } = true;
    public bool Incremental { get; set; } = false;
}

internal sealed class ScanProgressState
{
    public bool Running { get; set; }
    public bool Done { get; set; }
    public string Mode { get; set; } = "Full";
    public string Phase { get; set; } = "Idle";
    public string CurrentSource { get; set; } = "";
    // Issue/bug is: ScanProgressState only tracked completed source folders, so the progress bar froze during multi-GB Base Game or large mod .pak scans and never showed the active .pak filename.
    // Solution is: expose live CurrentPak, ScannedPaks, TotalPaks, CurrentSourceAssetsDone, CurrentSourceAssetsTotal, and weighted Percent updated throughout ScanDirectory.
    public string CurrentPak { get; set; } = "";
    public int CompletedSources { get; set; }
    public int TotalSources { get; set; }
    public int ScannedPaks { get; set; }
    public int TotalPaks { get; set; }
    public int CurrentSourceAssetsDone { get; set; }
    public int CurrentSourceAssetsTotal { get; set; }
    public double Percent { get; set; }
    public int SkippedUnchanged { get; set; }
    public int ItemsFound { get; set; }
    public int WarningCount { get; set; }
    public string Error { get; set; } = "";
    public Dictionary<string, int> CountsByCategory { get; set; } = new();
}

internal sealed class SaveItemDto
{
    public string GuidHex { get; set; } = "";
    public string AssetType { get; set; } = "";
    public string ItemId { get; set; } = "";
    public string HealthState { get; set; } = "EMWHealthState::Healthy";
    public int Count { get; set; } = 1;
}

internal sealed class SaveFactionStandingDto
{
    public string FactionId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public int Standing { get; set; }
}

internal sealed class SaveMechDto
{
    public string GuidHex { get; set; } = "";
    public string AssetId { get; set; } = "";
    public string CustomName { get; set; } = "";
    public string Location { get; set; } = "Cold Storage";
    public int BaySlot { get; set; }
}

internal sealed class SavePilotSkillDto
{
    public int Cap { get; set; }
    public int TotalExp { get; set; }
}

internal sealed class SavePilotDto
{
    public int Index { get; set; }
    public string Callsign { get; set; } = "";
    public bool IsPlayer { get; set; }
    public SavePilotSkillDto Ballistics { get; set; } = new();
    public SavePilotSkillDto Energy { get; set; } = new();
    public SavePilotSkillDto Missile { get; set; } = new();
    public SavePilotSkillDto Evasiveness { get; set; } = new();
    public SavePilotSkillDto Shielding { get; set; } = new();
    public SavePilotSkillDto HeatManagement { get; set; } = new();
    // Issue/bug is: SavePilotDto only exposed the six numeric skills and could not represent PilotTraits or PilotOverhaul GameplayTagContainer quirks.
    // Solution is: add Traits, Quirks, read-only SystemTags, and explicit dirty flags so unmodified pilots are never rewritten on save.
    public List<string> Traits { get; set; } = new();
    public List<string> Quirks { get; set; } = new();
    public List<string> SystemTags { get; set; } = new();
    public bool TraitsModified { get; set; }
    public bool QuirksModified { get; set; }
    public int? PositiveQuirkCap { get; set; }
    public string PortraitId { get; set; } = "";
    public bool PortraitModified { get; set; }
}

internal sealed class DlcPathwayDto
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Window { get; set; } = "";
    public string Status { get; set; } = "Upcoming"; // Completed, Active, Available, Upcoming, Missed
    public string Countdown { get; set; } = "";
    public string Urgency { get; set; } = "Normal"; // Normal, Approaching, Urgent
    public string Summary { get; set; } = "";
    public int? DaysToTrigger { get; set; }
    public int? DaysToDeadline { get; set; }
    public bool HasExpiry { get; set; }
}

internal sealed class SaveCampaignProgressDto
{
    public string CurrentDateDisplay { get; set; } = "Unknown";
    public string StartDateDisplay { get; set; } = "Unknown";
    public int CurrentYear { get; set; } = 3015;
    public int DaysElapsed { get; set; }
    public string CurrentSystemName { get; set; } = "";
    public string CurrentRegion { get; set; } = "";
    public string TrackedObjective { get; set; } = "";
    public List<string> ActiveObjectives { get; set; } = new();
    public List<string> HistoryEvents { get; set; } = new();
    public List<DlcPathwayDto> DlcPathways { get; set; } = new();
}

internal sealed class SaveLoadResponse
{
    public string Revision { get; set; } = "";
    public string SavePath { get; set; } = "";
    public string FileName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public long Cbills { get; set; }
    public int Reputation { get; set; }
    public bool HasReputation { get; set; }
    public List<SaveItemDto> Weapons { get; set; } = new();
    public List<SaveItemDto> Equipment { get; set; } = new();
    public List<SaveFactionStandingDto> FactionStandings { get; set; } = new();
    public List<SaveMechDto> Mechs { get; set; } = new();
    public int ActiveBayCapacity { get; set; } = 9;
    public List<SavePilotDto> Pilots { get; set; } = new();
    public bool CantinasLocked { get; set; } = true;
    public List<string> UnlockedMechTraits { get; set; } = new();
    public bool Mw5Running { get; set; }
    public SaveCampaignProgressDto CampaignProgress { get; set; } = new();
}

internal sealed class SaveWriteRequest
{
    public string Revision { get; set; } = "";
    public string SavePath { get; set; } = "";
    [JsonProperty(Required=Required.Always)]
    public bool SkipBackup { get; set; } = false;
    [JsonProperty(Required=Required.Always)]
    public long Cbills { get; set; }
    public int? Reputation { get; set; }
    [JsonProperty(Required=Required.Always)]
    public List<SaveItemDto> Weapons { get; set; } = new();
    [JsonProperty(Required=Required.Always)]
    public List<SaveItemDto> Equipment { get; set; } = new();
    public List<SaveFactionStandingDto>? FactionStandings { get; set; }
    public List<SavePilotDto>? Pilots { get; set; }
    public List<string>? UnlockedMechTraits { get; set; }
}

internal sealed class AddMechRequest
{
    public string Revision { get; set; } = "";
    public string SavePath { get; set; } = "";
    public string MechAssetId { get; set; } = "";
    public string AssetPath { get; set; } = "";
    public string SourceMod { get; set; } = "";
    public string GameDir { get; set; } = "";
    public string ModsDir { get; set; } = "";
    public string ExtraModsDir { get; set; } = "";
    public string TargetMode { get; set; } = "active"; // "active" or "cold"
    public float Tonnage { get; set; } = 50f;
    public bool Stripped { get; set; } = false;
}

internal sealed class MoveMechRequest
{
    public string Revision { get; set; } = "";
    public string SavePath { get; set; } = "";
    public string GuidHex { get; set; } = "";
    public string TargetMode { get; set; } = "active"; // "active" or "cold"
}

internal sealed class DeleteMechRequest
{
    public string Revision { get; set; } = "";
    public string SavePath { get; set; } = "";
    public string GuidHex { get; set; } = "";
}

internal sealed class StockMechWeaponSlot
{
    public string HardpointSlotId { get; set; } = "";
    public string AssetType { get; set; } = "MWProjectileWeaponDataAsset";
    public string WeaponId { get; set; } = "";
}

internal sealed class StockMechEquipSlot
{
    public int SlotId { get; set; }
    public string SlotTypeAssetType { get; set; } = "MWSlotTypeDataAsset";
    public string SlotTypeName { get; set; } = "General_SlotType";
    public string EquipAssetType { get; set; } = "MWEquipmentDataAsset";
    public string EquipId { get; set; } = "";
}

internal sealed class StockMechPartEquip
{
    public string MechPartEnum { get; set; } = "EMechParts::CenterTorso";
    public List<StockMechEquipSlot> SlottedEquipment { get; set; } = new();
}

internal sealed class StockMechBlueprint
{
    public string MechAssetId { get; set; } = "";
    public bool FoundLoadoutAsset { get; set; }
    public float[] Structure { get; set; } = new float[8]; // H, CT, LT, RT, LA, RA, LL, RL
    public float[] Armor { get; set; } = new float[8];
    public float[] RearArmor { get; set; } = new float[3]; // CTR, LTR, RTR
    public List<StockMechWeaponSlot> Weapons { get; set; } = new();
    public List<StockMechPartEquip> PartEquipment { get; set; } = new();
}

internal static class Mw5SaveService
{
    private static readonly byte[] ZeroGuid16 = new byte[16];

    private sealed class InventoryLayout
    {
        public int PmdOuterSizeOffset { get; set; }
        public int PmdInnerCountOffset { get; set; }
        public int InvObjSizeOffset { get; set; }
        public ulong InvObjSize { get; set; }
        public int CbillsOffset { get; set; }
        public int BlockStart { get; set; }
        public int BlockEnd { get; set; }
        public long Cbills { get; set; }
        public List<SaveItemDto> Weapons { get; set; } = new();
        public List<SaveItemDto> Equipment { get; set; } = new();
    }

    private static readonly object SessionBackupLock = new();
    private static readonly Dictionary<string,string> SessionBackedUpSaves = new(StringComparer.OrdinalIgnoreCase);

    private static string ResolveSaveDisplayName(string savePath)
    {
        // Issue/bug is: Save Editor header displayed the raw hexadecimal .sav filename instead of the in-game campaign and save name.
        // Solution is: look up sibling Campaign.json to resolve the friendly company and save name, falling back to the filename.
        string fileName = Path.GetFileName(savePath);
        string stem = Path.GetFileNameWithoutExtension(savePath);
        try
        {
            string? dir = Path.GetDirectoryName(savePath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                string cj = Path.Combine(dir, "Campaign.json");
                if (File.Exists(cj))
                {
                    var jobj = JObject.Parse(File.ReadAllText(cj, Encoding.UTF8));
                    string company = (jobj["Name"]?.Value<string>() ?? "").Trim();
                    string saveName = "";
                    if (jobj["Saves"] is JArray arr)
                    {
                        foreach (var tok in arr)
                        {
                            if (tok is not JObject so) continue;
                            string sfn = (so["SaveFileName"]?.Value<string>() ?? "").Trim();
                            if (sfn.Equals(stem, StringComparison.OrdinalIgnoreCase)
                                || sfn.Equals(fileName, StringComparison.OrdinalIgnoreCase))
                            {
                                saveName = (so["Name"]?.Value<string>() ?? "").Trim();
                                break;
                            }
                        }
                    }
                    if (!string.IsNullOrWhiteSpace(company) && !string.IsNullOrWhiteSpace(saveName))
                        return $"{company} | {saveName}";
                    if (!string.IsNullOrWhiteSpace(saveName))
                        return saveName;
                    if (!string.IsNullOrWhiteSpace(company))
                        return $"{company} | {fileName}";
                }
            }
        }
        catch { }
        return fileName;
    }

    public static SaveLoadResponse LoadSave(string savePath, bool refresh = false)
    {
        if (string.IsNullOrWhiteSpace(savePath) || !File.Exists(savePath))
        {
            throw new FileNotFoundException("Save file not found.", savePath);
        }
        if (!refresh) lock (SessionBackupLock) { SessionBackedUpSaves.Remove(Path.GetFullPath(savePath)); }

        byte[] data = File.ReadAllBytes(savePath);
        var layout = ParseLayout(data);
        var (hasRep, reputation, factions) = ParseMercCompany(data);
        var (mechs, bayCap) = ParseOwnedMechs(data);
        var pilots = ParsePilots(data);
        var (cantinasLocked, unlockedTraits) = ParseCantinaState(data);

        return new SaveLoadResponse
        {
            Revision = Digest(data),
            SavePath = savePath,
            FileName = Path.GetFileName(savePath),
            DisplayName = ResolveSaveDisplayName(savePath),
            Cbills = layout.Cbills,
            HasReputation = hasRep,
            Reputation = reputation,
            Weapons = layout.Weapons,
            Equipment = layout.Equipment,
            FactionStandings = factions,
            Mechs = mechs,
            ActiveBayCapacity = bayCap,
            Pilots = pilots,
            CantinasLocked = cantinasLocked,
            UnlockedMechTraits = unlockedTraits,
            Mw5Running = IsMw5Running(),
            CampaignProgress = ParseCampaignProgress(data, cantinasLocked, savePath)
        };
    }

    public static OverlaySnapshotDto ReadOverlaySnapshot(string savePath)
    {
        if (string.IsNullOrWhiteSpace(savePath) || !File.Exists(savePath))
        {
            throw new FileNotFoundException("Save file not found.", savePath);
        }
        byte[] data;
        using (var fs = new FileStream(savePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var ms = new MemoryStream())
        {
            fs.CopyTo(ms);
            data = ms.ToArray();
        }
        var (hasRep, reputation, _) = ParseMercCompany(data);
        var (cantinasLocked, _) = ParseCantinaState(data);
        var progress = ParseCampaignProgress(data, cantinasLocked, savePath);
        return new OverlaySnapshotDto
        {
            SavePath = savePath,
            DisplayName = ResolveSaveDisplayName(savePath),
            HasReputation = hasRep,
            Reputation = reputation,
            CampaignProgress = progress,
            SyncedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'")
        };
    }

    public static (string BackupPath, int WeaponCount, int EquipmentCount, long Cbills, int FactionsUpdated) WriteSave(SaveWriteRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.SavePath) || !File.Exists(req.SavePath))
        {
            throw new FileNotFoundException("Save file not found.", req.SavePath);
        }

        byte[] orig = File.ReadAllBytes(req.SavePath);
        CheckInput(req.SavePath, orig, req.Revision);
        var layout = ParseLayout(orig);

        EnsureSaveWritable(req.SavePath);

        var weaponsClean = (req.Weapons ?? new List<SaveItemDto>())
            .Where(w => !string.IsNullOrWhiteSpace(w.ItemId) && w.Count > 0)
            .ToList();
        var equipClean = (req.Equipment ?? new List<SaveItemDto>())
            .Where(e => !string.IsNullOrWhiteSpace(e.ItemId) && e.Count > 0)
            .ToList();

        // Issue/bug is: rebuilding every save could discard mod fields or regenerate stack identifiers.
        // Solution is: copy untouched blocks verbatim and require lossless reconstruction before changing them.
        Require(req.Cbills >= 0 && weaponsClean.Count == req.Weapons!.Count && equipClean.Count == req.Equipment!.Count,
            "Invalid inventory submission.");
        bool reuse = SameItems(layout.Weapons,weaponsClean) && SameItems(layout.Equipment,equipClean);
        if (!reuse)
        {
            Require(orig.AsSpan(layout.BlockStart,layout.BlockEnd-layout.BlockStart).SequenceEqual(
                BuildInventoryThreeProps(layout.Cbills,layout.Weapons,layout.Equipment)),
                "Unrecognized inventory fields. Original preserved.");
            var ids = new HashSet<Guid>();
            foreach (var item in weaponsClean.Concat(equipClean))
                Require(Guid.TryParseExact(item.GuidHex,"N",out var id) && id != Guid.Empty && ids.Add(id),
                    "Missing or duplicate stack identity. Reload the save.");
        }
        byte[] newBlock = reuse ? orig[layout.BlockStart..layout.BlockEnd] : BuildInventoryThreeProps(req.Cbills, weaponsClean, equipClean);
        // Issue/bug is: a cash-only edit could require rewriting unrelated mod inventory.
        // Solution is: change only the existing Int64 payload when the stacks are unchanged.
        if (reuse && req.Cbills != layout.Cbills)
        {
            Require(layout.CbillsOffset >= layout.BlockStart && layout.CbillsOffset <= layout.BlockEnd - 8,
                "Missing C-Bills value. Original preserved.");
            BitConverter.GetBytes(req.Cbills).CopyTo(newBlock, layout.CbillsOffset-layout.BlockStart);
        }
        long delta = newBlock.LongLength - (layout.BlockEnd - layout.BlockStart);

        byte[] output = new byte[orig.LongLength + delta];
        Buffer.BlockCopy(orig, 0, output, 0, layout.BlockStart);
        Buffer.BlockCopy(newBlock, 0, output, layout.BlockStart, newBlock.Length);
        Buffer.BlockCopy(orig, layout.BlockEnd, output, layout.BlockStart + newBlock.Length, orig.Length - layout.BlockEnd);

        ulong oldPmdOuter = BitConverter.ToUInt64(orig, layout.PmdOuterSizeOffset);
        uint oldPmdInner = BitConverter.ToUInt32(orig, layout.PmdInnerCountOffset);
        ulong oldInvSize = layout.InvObjSize;

        WriteUInt64(output, layout.PmdOuterSizeOffset, checked((ulong)((long)oldPmdOuter + delta)));
        WriteUInt32(output, layout.PmdInnerCountOffset, checked((uint)((long)oldPmdInner + delta)));
        WriteUInt64(output, layout.InvObjSizeOffset, checked((ulong)((long)oldInvSize + delta)));

        int factionsUpdated = PatchMercCompanyInPlace(output, req.Reputation, req.FactionStandings);
        PatchPilotsInPlace(output, req.Pilots);
        // Issue/bug is: editing pilot traits or PilotOverhaul quirk tags changes byte length inside PilotRoster and requires synchronized container updates.
        // Solution is: run PatchPilotTraitsAndQuirks after fixed-size skill edits so enclosing PersistentModelData, RosterModel, and PilotRoster sizes stay exact.
        output = PatchPilotTraitsAndQuirks(output, req.Pilots);
        if (req.UnlockedMechTraits != null)
        {
            var (isLocked, previous) = ParseCantinaState(output);
            if (!isLocked && !previous.Where(x=>!x.StartsWith("MechroleTrait_",StringComparison.OrdinalIgnoreCase)).ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(req.UnlockedMechTraits))
            {
                output = PatchUnlockedTraits(output, req.UnlockedMechTraits);
                    var applied = ParseCantinaState(output).UnlockedTraits;
                    var expectedTraits = previous.Where(x=>x.StartsWith("MechroleTrait_",StringComparison.OrdinalIgnoreCase))
                        .Concat(req.UnlockedMechTraits).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    Require(expectedTraits.SetEquals(applied), "Cantina changes did not round-trip.");
            }
        }

        // Issue/bug is: mechs moved to Cold Storage in v1.0.0/v1.0.1 had slot=0 in MechStorageList without EMechLoadoutType::ColdStorageLoadout, causing MW5 to drop them back into the Active MechBay on load.
        // Solution is: automatically stamp EMechLoadoutType::ColdStorageLoadout onto any owned slot-0 mech missing the tag on save.
        output = RepairUntaggedColdStorageMechs(output);
        // Issue/bug is: already-outfitted Bay9-added mechs in YAML saves were missing YAML_VANILLA_COUNTERWEIGHT_SLOT / YAML_VANILLA_UAVCOMPONENT in CenterTorso and broke on mission spawn.
        // Solution is: repair any owned mech missing that hidden CenterTorso slot when saving a YAML save.
        output = RepairYamlCounterweightOnOwnedMechs(output);
        // Issue/bug is: earlier repair passes using seCount left duplicate SlotIds inside CenterTorso on outfitted mechs.
        // Solution is: deduplicate any repeated SlotId values inside each mech's CenterTorso in place (4-byte int patch, zero byte shifts).
        RepairDuplicateCenterTorsoSlotIds(output);

        var updated = ParseLayout(output);
        Require(updated.Cbills == req.Cbills && SameItems(updated.Weapons,weaponsClean) && SameItems(updated.Equipment,equipClean),
            "Inventory verification failed.");
        CheckPilotEdits(output,req.Pilots);

        // Issue/bug is: an absent or shifted faction record could silently skip an edit.
        // Solution is: check submitted standings and reputation on the finished buffer.
        if (req.Reputation.HasValue || req.FactionStandings?.Count > 0)
        {
            var company = ParseMercCompany(output);
            Require(!req.Reputation.HasValue || company.HasReputation && company.Reputation == req.Reputation, "Reputation mismatch.");
            foreach (var f in req.FactionStandings ?? new())
                Require(company.Factions.Any(x=>x.FactionId==f.FactionId && x.Standing==f.Standing), "Faction mismatch.");
        }
        string backupPath = CreateBackupAndWriteAtomically(req.SavePath, output, req.Revision, skipBackup: req.SkipBackup);

        return (backupPath, weaponsClean.Count, equipClean.Count, req.Cbills, factionsUpdated);
    }

    private static bool SameItems(List<SaveItemDto> a,List<SaveItemDto> b) =>
        a.Count == b.Count && a.Zip(b).All(pair =>
            string.Equals(pair.First.GuidHex,pair.Second.GuidHex,StringComparison.OrdinalIgnoreCase)
            && pair.First.AssetType == pair.Second.AssetType && pair.First.ItemId == pair.Second.ItemId
            && pair.First.HealthState == pair.Second.HealthState && pair.First.Count == pair.Second.Count);

    // Issue/bug is: a valid container can still contain the wrong edit.
    // Solution is: compare requested changes against a fresh parse before any disk operation.
    private static void CheckPilotEdits(byte[] output, List<SavePilotDto>? requested)
    {
        if (requested == null || requested.Count == 0) return;
        var pilots = ParsePilots(output);
        foreach (var desired in requested)
        {
            Require(desired.Index >= 0 && desired.Index < pilots.Count, "Pilot not found.");
            var actual = pilots[desired.Index];
            // Callsign may be derived from a changed portrait. Identity uses the input revision and roster index.
            if (desired.PortraitModified) Require(actual.PortraitId == desired.PortraitId, "Portrait not applied.");
            if (desired.TraitsModified) Require(actual.Traits.SequenceEqual(desired.Traits), "Trait edit not applied.");
            if (desired.QuirksModified)
            {
                Require(actual.Quirks.SequenceEqual(desired.Quirks), "Quirk edit not applied.");
                if (desired.PositiveQuirkCap is int cap)
                    Require(actual.SystemTags.Contains($"PilotQuirk.Logic.QuirkCap.{cap}Positive",StringComparer.OrdinalIgnoreCase),
                        "Quirk cap not applied.");
            }
            foreach (var name in new[]{"Ballistics","Energy","Missile","Evasiveness","Shielding","HeatManagement"})
            {
                var a = GetPilotSkill(actual,name)!;
                var b = GetPilotSkill(desired,name)!;
                Require(a.Cap == b.Cap && a.TotalExp == b.TotalExp, $"Pilot {desired.Index}: {name} mismatch.");
            }
        }
    }

    private static InventoryLayout ParseLayout(byte[] data)
    {
        int pmdName = IndexOfAscii(data, "PersistentModelData\0", 0);
        if (pmdName < 0) throw new InvalidDataException("Not a valid MW5 save file (missing PersistentModelData).");

        int pmdArr = IndexOfAscii(data, "ArrayProperty\0", pmdName);
        if (pmdArr < 0) throw new InvalidDataException("Invalid PersistentModelData header.");
        int pmdOuterSizeOffset = pmdArr + "ArrayProperty\0".Length;
        ulong pmdOuterSize = BitConverter.ToUInt64(data, pmdOuterSizeOffset);
        int p = pmdOuterSizeOffset + 8;
        string innerType = ReadFString(data, ref p);
        if (innerType != "ByteProperty") throw new InvalidDataException($"Unexpected PersistentModelData inner type: {innerType}");
        p += 1;
        int pmdInnerCountOffset = p;
        uint pmdInnerCount = BitConverter.ToUInt32(data, pmdInnerCountOffset);
        if (pmdOuterSize != (ulong)pmdInnerCount + 4UL)
        {
            throw new InvalidDataException("PersistentModelData size mismatch; aborting to protect save integrity.");
        }

        int invName = IndexOfAscii(data, "InventoryModel\0", pmdInnerCountOffset);
        if (invName < 0) throw new InvalidDataException("InventoryModel not found in save file.");
        int invOp = IndexOfAscii(data, "ObjectProperty\0", invName);
        if (invOp < 0) throw new InvalidDataException("InventoryModel ObjectProperty header not found.");
        int invObjSizeOffset = invOp + "ObjectProperty\0".Length;
        ulong invObjSize = BitConverter.ToUInt64(data, invObjSizeOffset);
        int pos = invObjSizeOffset + 8 + 1;
        string clsName = ReadFString(data, ref pos);
        if (!clsName.Contains("MWInventoryModel", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Unexpected InventoryModel class: {clsName}");
        }

        // Issue/bug is: a shifted InventoryModel end could pass a containment test.
        // Solution is: require a complete object and its exact terminating property.
        int invEnd = checked(invObjSizeOffset + 9 + (int)invObjSize);
        // MW5 can serialize a zero count after the final None. Never consume the next model to pad a bad size.
        Require(invEnd <= data.Length && invEnd >= pos + 9 && IsValidGvasAsciiIdentifier(data,invEnd) &&
            (data.AsSpan(invEnd-9,9).SequenceEqual(FStr("None")) ||
             (invEnd >= pos + 13 && BitConverter.ToUInt32(data,invEnd-4)==0 &&
              data.AsSpan(invEnd-13,9).SequenceEqual(FStr("None")))),
            "InventoryModel terminator mismatch.");
        int cbillsPropStart = -1, cbillsOffset = -1;
        int equipPropEnd = -1;
        long cbills = 0;
        var weapons = new List<SaveItemDto>();
        var equipment = new List<SaveItemDto>();

        while (pos < invEnd)
        {
            int propStart = pos;
            string propName = ReadFString(data, ref pos);
            if (string.IsNullOrEmpty(propName) || propName == "None") break;
            string propType = ReadFString(data, ref pos);
            ulong propSize = BitConverter.ToUInt64(data, pos);
            pos += 8;

            if (propType == "StructProperty")
            {
                _ = ReadFString(data, ref pos);
                pos += 16 + 1;
            }
            else if (propType == "ArrayProperty" || propType == "EnumProperty")
            {
                _ = ReadFString(data, ref pos);
                pos += 1;
            }
            else if (propType == "BoolProperty")
            {
                pos += 2;
            }
            else
            {
                pos += 1;
            }

            int valStart = pos;
            int valEnd = valStart + (int)propSize;
            Require(valEnd >= valStart && valEnd <= invEnd && invEnd <= data.Length, "Inventory property overflow.");

            if (propName == "AvailableCBills" && propType == "StructProperty")
            {
                cbillsPropStart = propStart;
                cbills = ParseCBills(data, valStart, valEnd, out cbillsOffset);
            }
            else if (propName == "WeaponInventory" && propType == "StructProperty")
            {
                weapons = ParseInventoryStruct(data, valStart, valEnd);
            }
            else if (propName == "EquipmentInventory" && propType == "StructProperty")
            {
                equipment = ParseInventoryStruct(data, valStart, valEnd);
                equipPropEnd = valEnd;
            }

            pos = valEnd;
        }

        if (cbillsPropStart < 0 || equipPropEnd < 0 || equipPropEnd <= cbillsPropStart)
        {
            throw new InvalidDataException("Could not locate AvailableCBills/WeaponInventory/EquipmentInventory contiguous block.");
        }

        return new InventoryLayout
        {
            PmdOuterSizeOffset = pmdOuterSizeOffset,
            PmdInnerCountOffset = pmdInnerCountOffset,
            InvObjSizeOffset = invObjSizeOffset,
            InvObjSize = invObjSize,
            CbillsOffset = cbillsOffset,
            BlockStart = cbillsPropStart,
            BlockEnd = equipPropEnd,
            Cbills = cbills,
            Weapons = weapons,
            Equipment = equipment
        };
    }

    private static long ParseCBills(byte[] data, int start, int end, out int valueOffset)
    {
        valueOffset = -1;
        int pos = start;
        while (pos < end)
        {
            string name = ReadFString(data, ref pos);
            if (string.IsNullOrEmpty(name) || name == "None") break;
            string ptype = ReadFString(data, ref pos);
            ulong psize = BitConverter.ToUInt64(data, pos);
            pos += 8 + 1;
            if (name == "Value" && ptype == "Int64Property" && psize == 8 && pos <= end-8)
            {
                valueOffset = pos;
                return BitConverter.ToInt64(data, pos);
            }
            pos += (int)psize;
        }
        return 0;
    }

    private static List<SaveItemDto> ParseInventoryStruct(byte[] data, int start, int end)
    {
        var items = new List<SaveItemDto>();
        int pos = start;
        while (pos < end)
        {
            string name = ReadFString(data, ref pos);
            if (string.IsNullOrEmpty(name) || name == "None") break;
            string ptype = ReadFString(data, ref pos);
            ulong psize = BitConverter.ToUInt64(data, pos);
            pos += 8;
            if (ptype == "ArrayProperty")
            {
                string innerType = ReadFString(data, ref pos);
                pos += 1;
                int arrStart = pos;
                int arrEnd = arrStart + (int)psize;
                if (name == "Items" && innerType == "StructProperty")
                {
                    int p = arrStart;
                    int count = BitConverter.ToInt32(data, p); p += 4;
                    // Issue/bug is: a shorter inner Items span could be hidden by the outer inventory size.
                    // Solution is: verify both ends and the declared number of complete elements.
                    Require(ReadFString(data,ref p)=="Items" && ReadFString(data,ref p)=="StructProperty", "Invalid inventory array header.");
                    ulong itemBytes = BitConverter.ToUInt64(data, p); p += 8;
                    _ = ReadFString(data, ref p);
                    p += 16 + 1;
                    Require(p <= arrEnd && (ulong)(arrEnd-p) == itemBytes, "Inventory inner size mismatch.");
                    Require(count >= 0 && count <= (arrEnd-p)/9 && arrEnd <= end, "Invalid inventory count or length.");
                    for (int i = 0; i < count && p < arrEnd; i++)
                    {
                        items.Add(ParseSingleInventoryElement(data, ref p, arrEnd));
                    }
                    Require(p == arrEnd && items.Count == count, "Inventory item count mismatch.");
                }
                pos = arrEnd;
            }
            else
            {
                pos += 1 + (int)psize;
            }
        }
        return items;
    }

    private static SaveItemDto ParseSingleInventoryElement(byte[] data, ref int pos, int limit)
    {
        var dto = new SaveItemDto();
        while (pos < limit)
        {
            string name = ReadFString(data, ref pos);
            if (string.IsNullOrEmpty(name) || name == "None") break;
            string ptype = ReadFString(data, ref pos);
            ulong psize = BitConverter.ToUInt64(data, pos);
            pos += 8;
            if (ptype == "StructProperty")
            {
                _ = ReadFString(data, ref pos);
                pos += 16 + 1;
                int sStart = pos, sEnd = sStart + (int)psize;
                if (name == "ItemId")
                {
                    int gOff = IndexOfAscii(data, "Guid\0", sStart);
                    if (gOff > 0 && gOff + 5 + 17 + 16 <= sEnd) dto.GuidHex = Convert.ToHexString(data, gOff + 5 + 17, 16);
                }
                else if (name == "ItemData") ParseItemDataBlock(data, sStart, sEnd, dto);
                pos = sEnd;
            }
            else if (ptype == "IntProperty")
            {
                pos += 1;
                if (name == "Count" && psize == 4) dto.Count = BitConverter.ToInt32(data, pos);
                pos += (int)psize;
            }
            else if (ptype == "EnumProperty")
            {
                _ = ReadFString(data, ref pos);
                pos += 1 + (int)psize;
            }
            else
            {
                pos += 1 + (int)psize;
            }
        }
        return dto;
    }

    private static void ParseItemDataBlock(byte[] data, int start, int end, SaveItemDto dto)
    {
        int patOff = IndexOfAscii(data, "PrimaryAssetType\0", start);
        if (patOff >= 0 && patOff < end)
        {
            int np = IndexOfAscii(data, "NameProperty\0", patOff);
            if (np >= 0 && np < end) { int p = np + "NameProperty\0".Length + 8 + 1; dto.AssetType = ReadFString(data, ref p); }
        }
        int panOff = IndexOfAscii(data, "PrimaryAssetName\0", start);
        if (panOff >= 0 && panOff < end)
        {
            int np = IndexOfAscii(data, "NameProperty\0", panOff);
            if (np >= 0 && np < end) { int p = np + "NameProperty\0".Length + 8 + 1; dto.ItemId = ReadFString(data, ref p); }
        }
        int hsOff = IndexOfAscii(data, "HealthState\0", start);
        if (hsOff >= 0 && hsOff < end)
        {
            int ep = IndexOfAscii(data, "EMWHealthState\0", hsOff);
            if (ep >= 0 && ep < end) { int p = ep + "EMWHealthState\0".Length + 1; string hs = ReadFString(data, ref p); if (!string.IsNullOrWhiteSpace(hs)) dto.HealthState = hs; }
        }
    }

    private static byte[] BuildInventoryThreeProps(long cbills, List<SaveItemDto> weapons, List<SaveItemDto> equipment)
    {
        using var ms = new MemoryStream();
        WriteBytes(ms, PropStruct("AvailableCBills", "MWBigInt", Concat(PropInt64("Value", cbills), FStr("None"))));
        WriteBytes(ms, BuildInventoryContainer("WeaponInventory", "WeaponInventory", "ItemWeapon", true, weapons));
        WriteBytes(ms, BuildInventoryContainer("EquipmentInventory", "EquipmentInventory", "ItemEquipment", false, equipment));
        return ms.ToArray();
    }

    private static byte[] BuildInventoryContainer(string propName, string structName, string elemStructName, bool isWeapon, List<SaveItemDto> items)
    {
        using var elems = new MemoryStream();
        foreach (var item in items)
        {
            byte[] guidBytes = ResolveGuidBytes(item.GuidHex);
            string assetType = !string.IsNullOrWhiteSpace(item.AssetType) ? item.AssetType : (isWeapon ? "MWProjectileWeaponDataAsset" : "MWEquipmentDataAsset");
            string health = string.IsNullOrWhiteSpace(item.HealthState) ? "EMWHealthState::Healthy" : item.HealthState;
            WriteBytes(elems, BuildInventoryElement(isWeapon, guidBytes, assetType, item.ItemId, health, Math.Max(1, item.Count)));
        }

        byte[] elemBytes = elems.ToArray();
        using var arrPayload = new MemoryStream();
        WriteBytes(arrPayload, BitConverter.GetBytes(items.Count));
        WriteBytes(arrPayload, FStr("Items"));
        WriteBytes(arrPayload, FStr("StructProperty"));
        WriteBytes(arrPayload, BitConverter.GetBytes((ulong)elemBytes.Length));
        WriteBytes(arrPayload, FStr(elemStructName));
        WriteBytes(arrPayload, ZeroGuid16);
        arrPayload.WriteByte(0);
        WriteBytes(arrPayload, elemBytes);

        byte[] arrBytes = arrPayload.ToArray();
        byte[] itemsArrayProp = Concat(FStr("Items"), FStr("ArrayProperty"), BitConverter.GetBytes((ulong)arrBytes.Length), FStr("StructProperty"), new byte[] { 0 }, arrBytes);
        return PropStruct(propName, structName, Concat(itemsArrayProp, FStr("None")));
    }

    private static byte[] BuildInventoryElement(bool isWeapon, byte[] guid16, string assetType, string assetName, string healthState, int count)
    {
        byte[] itemId = PropStruct("ItemId", "ItemId", Concat(PropStruct("Value", "Guid", guid16), FStr("None")));
        byte[] pat = PropStruct("PrimaryAssetType", "PrimaryAssetType", Concat(PropName("Name", assetType), FStr("None")));
        byte[] pan = PropName("PrimaryAssetName", assetName);
        byte[] paid = PropStruct("ID", "PrimaryAssetId", Concat(pat, pan, FStr("None")));
        byte[] healthProp = PropEnum("HealthState", "EMWHealthState", healthState);
        byte[] itemData = isWeapon
            ? PropStruct("ItemData", "WeaponData", Concat(PropStruct("WeaponId", "WeaponDataAssetId", Concat(paid, FStr("None"))), healthProp, FStr("None")))
            : PropStruct("ItemData", "EquipmentData", Concat(PropStruct("EquipmentId", "EquipmentDataAssetId", Concat(paid, FStr("None"))), healthProp, FStr("None")));
        return Concat(itemId, itemData, PropInt32("Count", count), FStr("None"));
    }

    private static readonly Dictionary<string, string> KnownFactionNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Davion"] = "Federated Suns (House Davion)",
        ["Kurita"] = "Draconis Combine (House Kurita)",
        ["Liao"] = "Capellan Confederation (House Liao)",
        ["Steiner"] = "Lyran Commonwealth (House Steiner)",
        ["Marik"] = "Free Worlds League (House Marik)",
        ["Rasalhague"] = "Free Rasalhague Republic",
        ["Independent"] = "Independents",
        ["Outlaws"] = "Outlaws",
        ["OutworldsAlliance"] = "Outworlds Alliance",
        ["Periphery"] = "Periphery Realms",
        ["TaurianConcordat"] = "Taurian Concordat",
        ["MagistracyOfCanopus"] = "Magistracy of Canopus",
        ["InterstellarExpeditions"] = "Interstellar Expeditions",
        ["Bandits"] = "Bandits & Pirates",
        ["Mercenaries"] = "Mercenaries",
        ["ComStar"] = "ComStar",
        ["Wolf"] = "Clan Wolf",
        ["JadeFalcon"] = "Clan Jade Falcon",
        ["GhostBear"] = "Clan Ghost Bear",
        ["SmokeJaguar"] = "Clan Smoke Jaguar"
    };

    private static string FormatFactionDisplayName(string factionId)
    {
        if (string.IsNullOrWhiteSpace(factionId)) return "Unknown Faction";
        if (KnownFactionNames.TryGetValue(factionId, out string? known)) return known;
        var sb = new StringBuilder();
        for (int i = 0; i < factionId.Length; i++)
        {
            char c = factionId[i];
            if (i > 0 && char.IsUpper(c) && char.IsLower(factionId[i - 1])) sb.Append(' ');
            sb.Append(c == '_' ? ' ' : c);
        }
        return sb.ToString();
    }

    private static (bool HasReputation, int Reputation, List<SaveFactionStandingDto> Factions) ParseMercCompany(byte[] data)
    {
        var factions = new List<SaveFactionStandingDto>();
        int mcStart = IndexOfAscii(data, "/Script/MechWarrior.MWMercCompanyModel\0", 0);
        if (mcStart < 0) return (false, 0, factions);

        int mcEnd = Math.Min(data.Length, mcStart + 65536);
        int nextModel = IndexOfAscii(data, "/Script/MechWarrior.MWFinanceModel\0", mcStart);
        if (nextModel > mcStart) mcEnd = nextModel;

        bool hasRep = false;
        int reputation = 0;
        int repPos = IndexOfAscii(data, "Reputation\0", mcStart);
        if (repPos > mcStart && repPos < mcEnd)
        {
            int p = repPos + "Reputation\0".Length;
            string ptype = ReadFString(data, ref p);
            if (ptype == "IntProperty" && p + 13 <= mcEnd)
            {
                ulong sz = BitConverter.ToUInt64(data, p);
                p += 8 + 1;
                if (sz == 4)
                {
                    reputation = BitConverter.ToInt32(data, p);
                    hasRep = true;
                }
            }
        }

        int fslPos = IndexOfAscii(data, "FactionStandingList\0", mcStart);
        if (fslPos > mcStart && fslPos < mcEnd)
        {
            int stPos = IndexOfAscii(data, "Standings\0", fslPos);
            if (stPos > fslPos && stPos < mcEnd)
            {
                int p = stPos + "Standings\0".Length;
                string arrType = ReadFString(data, ref p);
                if (arrType == "ArrayProperty" && p + 8 < mcEnd)
                {
                    p += 8; // arrSize
                    _ = ReadFString(data, ref p); // StructProperty
                    p += 1; // guid flag
                    int count = BitConverter.ToInt32(data, p);
                    p += 4;
                    int cur = p;
                    for (int i = 0; i < count && i < 128 && cur < mcEnd; i++)
                    {
                        int pan = IndexOfAscii(data, "PrimaryAssetName\0", cur);
                        if (pan < 0 || pan >= mcEnd) break;
                        int q = pan + "PrimaryAssetName\0".Length;
                        string qType = ReadFString(data, ref q);
                        if (qType != "NameProperty") { cur = q; continue; }
                        q += 8 + 1;
                        string factionId = ReadFString(data, ref q);

                        int std = IndexOfAscii(data, "Standing\0", q);
                        if (std < 0 || std >= mcEnd) break;
                        int r = std + "Standing\0".Length;
                        string rType = ReadFString(data, ref r);
                        if (rType != "IntProperty" || r + 13 > mcEnd) { cur = r; continue; }
                        r += 8 + 1;
                        int standingVal = BitConverter.ToInt32(data, r);
                        factions.Add(new SaveFactionStandingDto
                        {
                            FactionId = factionId,
                            DisplayName = FormatFactionDisplayName(factionId),
                            Standing = standingVal
                        });
                        cur = r + 4;
                    }
                }
            }
        }

        return (hasRep, reputation, factions);
    }

    private static int PatchMercCompanyInPlace(byte[] output, int? newReputation, List<SaveFactionStandingDto>? newStandings)
    {
        if (!newReputation.HasValue && (newStandings == null || newStandings.Count == 0)) return 0;

        int mcStart = IndexOfAscii(output, "/Script/MechWarrior.MWMercCompanyModel\0", 0);
        if (mcStart < 0) return 0;

        int mcEnd = Math.Min(output.Length, mcStart + 65536);
        int nextModel = IndexOfAscii(output, "/Script/MechWarrior.MWFinanceModel\0", mcStart);
        if (nextModel > mcStart) mcEnd = nextModel;

        if (newReputation.HasValue)
        {
            int repPos = IndexOfAscii(output, "Reputation\0", mcStart);
            if (repPos > mcStart && repPos < mcEnd)
            {
                int p = repPos + "Reputation\0".Length;
                string ptype = ReadFString(output, ref p);
                if (ptype == "IntProperty" && p + 13 <= mcEnd)
                {
                    ulong sz = BitConverter.ToUInt64(output, p);
                    p += 8 + 1;
                    if (sz == 4)
                    {
                        BitConverter.GetBytes(newReputation.Value).CopyTo(output, p);
                    }
                }
            }
        }

        int updated = 0;
        if (newStandings != null && newStandings.Count > 0)
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in newStandings)
            {
                if (!string.IsNullOrWhiteSpace(f.FactionId)) map[f.FactionId] = f.Standing;
            }

            int fslPos = IndexOfAscii(output, "FactionStandingList\0", mcStart);
            if (fslPos > mcStart && fslPos < mcEnd)
            {
                int stPos = IndexOfAscii(output, "Standings\0", fslPos);
                if (stPos > fslPos && stPos < mcEnd)
                {
                    int p = stPos + "Standings\0".Length;
                    string arrType = ReadFString(output, ref p);
                    if (arrType == "ArrayProperty" && p + 8 < mcEnd)
                    {
                        p += 8;
                        _ = ReadFString(output, ref p);
                        p += 1;
                        int count = BitConverter.ToInt32(output, p);
                        p += 4;
                        int cur = p;
                        for (int i = 0; i < count && i < 128 && cur < mcEnd; i++)
                        {
                            int pan = IndexOfAscii(output, "PrimaryAssetName\0", cur);
                            if (pan < 0 || pan >= mcEnd) break;
                            int q = pan + "PrimaryAssetName\0".Length;
                            string qType = ReadFString(output, ref q);
                            if (qType != "NameProperty") { cur = q; continue; }
                            q += 8 + 1;
                            string factionId = ReadFString(output, ref q);

                            int std = IndexOfAscii(output, "Standing\0", q);
                            if (std < 0 || std >= mcEnd) break;
                            int r = std + "Standing\0".Length;
                            string rType = ReadFString(output, ref r);
                            if (rType != "IntProperty" || r + 13 > mcEnd) { cur = r; continue; }
                            ulong sz = BitConverter.ToUInt64(output, r);
                            r += 8 + 1;
                            if (sz == 4 && map.TryGetValue(factionId, out int desiredVal))
                            {
                                BitConverter.GetBytes(desiredVal).CopyTo(output, r);
                                updated++;
                            }
                            cur = r + 4;
                        }
                    }
                }
            }
        }

        return updated;
    }

    private static (List<SaveMechDto> Mechs, int BayCapacity) ParseOwnedMechs(byte[] data)
    {
        var mechs = new List<SaveMechDto>();

        // 1. Read active MechBay slot GUIDs from MWMechStorageModel -> MechStorageList
        int bayCapacity = 9;
        var activeSlots = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int msl = IndexOfAscii(data, "MechStorageList\0", 0);
        if (msl >= 0)
        {
            int p = msl + "MechStorageList\0".Length;
            string arrType = ReadFString(data, ref p);
            if (arrType == "ArrayProperty" && p + 8 < data.Length)
            {
                p += 8;
                _ = ReadFString(data, ref p);
                p += 1;
                int slotCount = BitConverter.ToInt32(data, p);
                if (slotCount > 0 && slotCount <= 64) bayCapacity = slotCount;
                p += 4;
                int cur = p;
                for (int i = 0; i < slotCount && i < 64 && cur < data.Length; i++)
                {
                    int gp = IndexOfAscii(data, "Guid\0", cur);
                    if (gp < 0) break;
                    int np = IndexOfAscii(data, "None\0", gp);
                    if (np < 20) break;
                    byte[] gBytes = new byte[16];
                    Buffer.BlockCopy(data, np - 20, gBytes, 0, 16);
                    if (!gBytes.All(b => b == 0))
                    {
                        activeSlots[Convert.ToHexString(gBytes).ToLowerInvariant()] = i + 1;
                    }
                    cur = np + 5;
                }
            }
        }

        // 2. Read MechLoadoutWrappers inside MWSaveStateModel
        int ss = IndexOfAscii(data, "/Script/MechWarrior.MWSaveStateModel\0", 0);
        if (ss < 0) return (mechs, bayCapacity);
        int mlw = IndexOfAscii(data, "MechLoadoutWrappers\0", ss);
        if (mlw < 0) return (mechs, bayCapacity);

        int mp = mlw + "MechLoadoutWrappers\0".Length;
        string mArrType = ReadFString(data, ref mp);
        if (mArrType != "ArrayProperty" || mp + 8 >= data.Length) return (mechs, bayCapacity);
        mp += 8;
        _ = ReadFString(data, ref mp);
        mp += 1;
        int mechCount = BitConverter.ToInt32(data, mp);
        mp += 4;

        int mCur = mp;
        for (int i = 0; i < mechCount && i < 512 && mCur < data.Length; i++)
        {
            int bd = IndexOfAscii(data, "ByteData\0", mCur);
            if (bd < 0) break;
            int q = bd + "ByteData\0".Length;
            string bdArrType = ReadFString(data, ref q);
            if (bdArrType != "ArrayProperty" || q + 8 >= data.Length) break;
            q += 8;
            _ = ReadFString(data, ref q); // ByteProperty
            q += 1;
            int byteLen = BitConverter.ToInt32(data, q);
            q += 4;
            if (byteLen <= 0 || q + byteLen > data.Length) break;

            int blobStart = q;
            int blobEnd = q + byteLen;
            mCur = blobEnd;

            string guidHex = "";
            int gp = IndexOfAscii(data, "Guid\0", blobStart);
            if (gp >= blobStart && gp < blobEnd)
            {
                int np = IndexOfAscii(data, "None\0", gp);
                if (np >= blobStart + 20 && np < blobEnd)
                {
                    byte[] gBytes = new byte[16];
                    Buffer.BlockCopy(data, np - 20, gBytes, 0, 16);
                    guidHex = Convert.ToHexString(gBytes).ToLowerInvariant();
                }
            }

            // Issue/bug is: Star System market mechs sit inside MechLoadoutWrappers even though the player does not own them.
            // Solution is: skip MarketLoadout and BuybackMarketLoadout entries.
            int mltPos = IndexOfAscii(data, "MarketLoadout", blobStart);
            if (mltPos >= blobStart && mltPos < blobEnd) continue;

            int mda = IndexOfAscii(data, "MWMechDataAsset\0", blobStart);
            if (mda < blobStart || mda >= blobEnd) continue;
            int pan = IndexOfAscii(data, "PrimaryAssetName\0", mda);
            if (pan < mda || pan >= blobEnd) continue;
            int r = pan + "PrimaryAssetName\0".Length;
            string rType = ReadFString(data, ref r);
            if (rType != "NameProperty" || r + 9 >= blobEnd) continue;
            r += 8 + 1;
            string assetId = ReadFString(data, ref r);
            if (string.IsNullOrWhiteSpace(assetId)) continue;

            string customName = "";
            int cnSearchEnd = Math.Min(blobEnd, r + 350);
            int cn = IndexOfAscii(data, "CustomName\0", r);
            if (cn >= r && cn < cnSearchEnd)
            {
                int c = cn + "CustomName\0".Length;
                string cType = ReadFString(data, ref c);
                if (cType == "StrProperty" && c + 9 < blobEnd)
                {
                    c += 8 + 1;
                    customName = ReadFString(data, ref c);
                }
            }

            // Issue/bug is: Mechs tagged with EMechLoadoutType::ColdStorageLoadout could be misclassified if only MechStorageList was checked.
            // Solution is: check for ColdStorageLoadout in the wrapper blob and force Cold Storage (BaySlot = 0) when present.
            bool isColdTagged = IndexOfAscii(data, "EMechLoadoutType::ColdStorageLoadout\0", blobStart) is int csPos && csPos >= blobStart && csPos < blobEnd;
            int bay = (!isColdTagged && activeSlots.TryGetValue(guidHex, out int slotNum)) ? slotNum : 0;
            mechs.Add(new SaveMechDto
            {
                GuidHex = guidHex,
                AssetId = assetId,
                CustomName = customName ?? "",
                BaySlot = bay,
                Location = bay > 0 ? $"Active Bay #{bay}" : "Cold Storage"
            });
        }

        // Sort Active MechBay slots first (by bay slot), then Cold Storage alphabetically
        var sorted = mechs
            .OrderBy(m => m.BaySlot > 0 ? 0 : 1)
            .ThenBy(m => m.BaySlot)
            .ThenBy(m => m.AssetId, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return (sorted, bayCapacity);
    }

    public static (string BackupPath, string Location, int BaySlot, int WeaponsLoaded, int EquipmentLoaded, bool UsedStockLoadout) AddStockMechToSave(string savePath, StockMechBlueprint bp, bool preferActiveBay, string revision)
    {
        if (string.IsNullOrWhiteSpace(savePath) || !File.Exists(savePath))
        {
            throw new FileNotFoundException("Save file not found.", savePath);
        }
        if (string.IsNullOrWhiteSpace(bp.MechAssetId))
        {
            throw new InvalidDataException("MechAssetId is required.");
        }

        byte[] orig = File.ReadAllBytes(savePath);
        CheckInput(savePath, orig, revision);

        // Locate PersistentModelData outer & inner length headers
        int pmdName = IndexOfAscii(orig, "PersistentModelData\0", 0);
        if (pmdName < 0) throw new InvalidDataException("Not a valid MW5 save file (missing PersistentModelData).");
        int pmdArr = IndexOfAscii(orig, "ArrayProperty\0", pmdName);
        if (pmdArr < 0) throw new InvalidDataException("Invalid PersistentModelData header.");
        int pmdOuterSizeOffset = pmdArr + "ArrayProperty\0".Length;
        ulong oldPmdOuter = BitConverter.ToUInt64(orig, pmdOuterSizeOffset);
        int p = pmdOuterSizeOffset + 8;
        _ = ReadFString(orig, ref p); // ByteProperty
        p += 1;
        int pmdInnerCountOffset = p;
        uint oldPmdInner = BitConverter.ToUInt32(orig, pmdInnerCountOffset);
        if (oldPmdOuter != (ulong)oldPmdInner + 4UL)
        {
            throw new InvalidDataException("PersistentModelData size mismatch; aborting to protect save integrity.");
        }

        // Locate SaveStateModel ObjectProperty size offset
        int ssName = IndexOfAscii(orig, "SaveStateModel\0", pmdInnerCountOffset);
        if (ssName < 0) throw new InvalidDataException("SaveStateModel not found in save file.");
        int ssOp = IndexOfAscii(orig, "ObjectProperty\0", ssName);
        if (ssOp < 0) throw new InvalidDataException("SaveStateModel ObjectProperty header not found.");
        int ssSizeOffset = ssOp + "ObjectProperty\0".Length;
        ulong oldSsSize = BitConverter.ToUInt64(orig, ssSizeOffset);

        // Locate MechLoadoutWrappers inside SaveStateModel
        int mlw = IndexOfAscii(orig, "MechLoadoutWrappers\0", ssSizeOffset);
        if (mlw < 0) throw new InvalidDataException("MechLoadoutWrappers not found in save file.");
        int mp = mlw + "MechLoadoutWrappers\0".Length;
        string mArrType = ReadFString(orig, ref mp);
        if (mArrType != "ArrayProperty") throw new InvalidDataException("Unexpected MechLoadoutWrappers type.");
        int arrSizeOffset = mp;
        ulong oldArrSize = BitConverter.ToUInt64(orig, arrSizeOffset);
        mp += 8;
        _ = ReadFString(orig, ref mp); // StructProperty
        mp += 1;
        int countOffset = mp;
        int oldCount = BitConverter.ToInt32(orig, countOffset);
        mp += 4;
        // Inner StructProperty tag (ActorSaveData)
        _ = ReadFString(orig, ref mp); // MechLoadoutWrappers
        _ = ReadFString(orig, ref mp); // StructProperty
        int innerSizeOffset = mp;
        ulong oldInnerSize = BitConverter.ToUInt64(orig, innerSizeOffset);
        mp += 8;
        _ = ReadFString(orig, ref mp); // ActorSaveData
        mp += 17; // 16-byte guid + 1-byte flag
        int insertOffset = mp + (int)oldInnerSize;

        // Extract existing Owner ObjectProperty string from the save's MechLoadoutWrappers
        string ownerPath = "/Game/Levels/BootstrapLevel.BootstrapLevel:PersistentLevel.MWPersistentModel_2147312169";
        int existingOwner = IndexOfAscii(orig, "Owner\0", mp);
        if (existingOwner > mp && existingOwner < insertOffset)
        {
            int op = existingOwner + "Owner\0".Length;
            string oType = ReadFString(orig, ref op);
            if (oType == "ObjectProperty" && op + 9 < insertOffset)
            {
                op += 8 + 1;
                string parsedOwner = ReadFString(orig, ref op);
                if (!string.IsNullOrWhiteSpace(parsedOwner)) ownerPath = parsedOwner;
            }
        }

        // Copy an existing SkinCustomization block so added mechs arrive painted instead of bare primer
        byte[]? skinPropBytes = ExtractFirstSkinCustomizationProp(orig, mp, insertOffset);

        // Issue/bug is: Bay9-added mechs in YAML saves lacked YAML's hidden CenterTorso YAML_VANILLA_COUNTERWEIGHT_SLOT / YAML_VANILLA_UAVCOMPONENT, causing under-map spawns and missing HUD in missions.
        // Solution is: detect YAML saves and automatically include YAML_VANILLA_COUNTERWEIGHT_SLOT -> YAML_VANILLA_UAVCOMPONENT in CenterTorso on new mechs.
        bool isYamlSave = IndexOfAscii(orig, "YAML_VANILLA_COUNTERWEIGHT_SLOT\0", 0) >= 0;
        if (isYamlSave)
        {
            bool hasUav = bp.PartEquipment.Any(pe => pe.SlottedEquipment.Any(s => string.Equals(s.SlotTypeName, "YAML_VANILLA_COUNTERWEIGHT_SLOT", StringComparison.OrdinalIgnoreCase)));
            if (!hasUav)
            {
                var ct = bp.PartEquipment.FirstOrDefault(pe => string.Equals(pe.MechPartEnum, "EMechParts::CenterTorso", StringComparison.OrdinalIgnoreCase));
                if (ct == null)
                {
                    ct = new StockMechPartEquip { MechPartEnum = "EMechParts::CenterTorso" };
                    bp.PartEquipment.Insert(0, ct);
                }
                ct.SlottedEquipment.Add(new StockMechEquipSlot
                {
                    SlotId = ct.SlottedEquipment.Count,
                    SlotTypeAssetType = "MWSlotTypeDataAsset",
                    SlotTypeName = "YAML_VANILLA_COUNTERWEIGHT_SLOT",
                    EquipAssetType = "MWAmmoDataAsset",
                    EquipId = "YAML_VANILLA_UAVCOMPONENT"
                });
            }
        }

        // Build fresh GUID + native ActorSaveData wrapper
        byte[] newGuid = Guid.NewGuid().ToByteArray();
        byte[] newWrapper = BuildMechActorSaveData(newGuid, bp, ownerPath, skinPropBytes, coldStorage: !preferActiveBay);
        long delta = newWrapper.LongLength;

        EnsureSaveWritable(savePath);

        // Assemble new save buffer with appended ActorSaveData
        byte[] output = new byte[orig.LongLength + delta];
        Buffer.BlockCopy(orig, 0, output, 0, insertOffset);
        Buffer.BlockCopy(newWrapper, 0, output, insertOffset, newWrapper.Length);
        Buffer.BlockCopy(orig, insertOffset, output, insertOffset + newWrapper.Length, orig.Length - insertOffset);

        // Update all 5 size/count headers
        WriteUInt64(output, pmdOuterSizeOffset, checked((ulong)((long)oldPmdOuter + delta)));
        WriteUInt32(output, pmdInnerCountOffset, checked((uint)((long)oldPmdInner + delta)));
        WriteUInt64(output, ssSizeOffset, checked((ulong)((long)oldSsSize + delta)));
        WriteUInt64(output, arrSizeOffset, checked((ulong)((long)oldArrSize + delta)));
        WriteUInt32(output, countOffset, checked((uint)(oldCount + 1)));
        WriteUInt64(output, innerSizeOffset, checked((ulong)((long)oldInnerSize + delta)));

        // If preferActiveBay, find first empty (all-zero) slot in MWMechStorageModel -> MechStorageList
        int assignedBay = 0;
        if (preferActiveBay)
        {
            int msl = IndexOfAscii(output, "MechStorageList\0", 0);
            if (msl >= 0 && msl < ssSizeOffset)
            {
                int sp = msl + "MechStorageList\0".Length;
                string sArrType = ReadFString(output, ref sp);
                if (sArrType == "ArrayProperty" && sp + 8 < ssSizeOffset)
                {
                    sp += 8;
                    _ = ReadFString(output, ref sp);
                    sp += 1;
                    int slotCount = BitConverter.ToInt32(output, sp);
                    sp += 4;
                    int cur = sp;
                    for (int i = 0; i < slotCount && i < 64 && cur < ssSizeOffset; i++)
                    {
                        int gp = IndexOfAscii(output, "Guid\0", cur);
                        if (gp < 0 || gp >= ssSizeOffset) break;
                        int np = IndexOfAscii(output, "None\0", gp);
                        if (np < 20 || np >= ssSizeOffset) break;
                        int guidOff = np - 20;
                        bool isZero = true;
                        for (int k = 0; k < 16; k++)
                        {
                            if (output[guidOff + k] != 0) { isZero = false; break; }
                        }
                        if (isZero)
                        {
                            Buffer.BlockCopy(newGuid, 0, output, guidOff, 16);
                            assignedBay = i + 1;
                            break;
                        }
                        cur = np + 5;
                    }
                }
            }
        }

        // Issue/bug is: a structurally valid wrapper can still target the wrong mech.
        // Solution is: require a unique owned identity and verify each operation by re-reading its result.
        Require(ParseOwnedMechs(output).Mechs.Count(m => m.GuidHex.Equals(Convert.ToHexString(newGuid),StringComparison.OrdinalIgnoreCase)
            && m.AssetId == bp.MechAssetId && m.BaySlot == assignedBay) == 1, "Added mech did not round-trip.");
        string backupPath = CreateBackupAndWriteAtomically(savePath, output, revision);

        int equipTotal = bp.PartEquipment.Sum(pe => pe.SlottedEquipment.Count);
        string loc = assignedBay > 0 ? $"Active Bay #{assignedBay}" : (preferActiveBay ? "Cold Storage (All Active Bays Full)" : "Cold Storage");
        return (backupPath, loc, assignedBay, bp.Weapons.Count, equipTotal, bp.FoundLoadoutAsset);
    }

    public static (string BackupPath, string Location, int BaySlot) MoveMechBayInPlace(string savePath, string guidHex, bool moveToActive, string revision)
    {
        if (string.IsNullOrWhiteSpace(savePath) || !File.Exists(savePath))
            throw new FileNotFoundException("Save file not found.", savePath);
        if (string.IsNullOrWhiteSpace(guidHex) || guidHex.Length != 32)
            throw new InvalidDataException("Invalid Mech GUID.");

        byte[] targetGuid = Convert.FromHexString(guidHex);
        byte[] output = File.ReadAllBytes(savePath);
        CheckInput(savePath, output, revision);

        Require(ParseOwnedMechs(output).Mechs.Count(m => m.GuidHex.Equals(guidHex,StringComparison.OrdinalIgnoreCase)) == 1, "Expected one owned mech.");
        int msl = IndexOfAscii(output, "MechStorageList\0", 0);
        if (msl < 0) throw new InvalidDataException("MechStorageList not found in save file.");
        int sp = msl + "MechStorageList\0".Length;
        string sArrType = ReadFString(output, ref sp);
        if (sArrType != "ArrayProperty") throw new InvalidDataException("Unexpected MechStorageList type.");
        sp += 8;
        _ = ReadFString(output, ref sp);
        sp += 1;
        int slotCount = BitConverter.ToInt32(output, sp);
        sp += 4;

        var slotOffsets = new List<int>();
        int cur = sp;
        for (int i = 0; i < slotCount && i < 64 && cur < output.Length; i++)
        {
            int gp = IndexOfAscii(output, "Guid\0", cur);
            if (gp < 0) break;
            int np = IndexOfAscii(output, "None\0", gp);
            if (np < 20) break;
            slotOffsets.Add(np - 20);
            cur = np + 5;
        }

        int existingIdx = -1;
        int firstEmptyIdx = -1;
        for (int i = 0; i < slotOffsets.Count; i++)
        {
            int off = slotOffsets[i];
            bool isMatch = true;
            bool isZero = true;
            for (int k = 0; k < 16; k++)
            {
                if (output[off + k] != targetGuid[k]) isMatch = false;
                if (output[off + k] != 0) isZero = false;
            }
            if (isMatch) existingIdx = i;
            if (isZero && firstEmptyIdx < 0) firstEmptyIdx = i;
        }

        int resultBay = 0;
        if (moveToActive)
        {
            if (existingIdx >= 0) throw new InvalidOperationException($"Mech is already in Active Bay #{existingIdx + 1}.");
            if (firstEmptyIdx < 0) throw new InvalidOperationException("All Active MechBay slots are full. Move a Mech to Cold Storage first.");
            Buffer.BlockCopy(targetGuid, 0, output, slotOffsets[firstEmptyIdx], 16);
            resultBay = firstEmptyIdx + 1;
        }
        else
        {
            if (existingIdx < 0) throw new InvalidOperationException("Mech is already in Cold Storage.");
            Array.Clear(output, slotOffsets[existingIdx], 16);
            resultBay = 0;
        }

        // Issue/bug is: only updating the 16-byte GUID in MechStorageList without toggling EMechLoadoutType::ColdStorageLoadout caused MW5 to revert moved mechs back to Active Bay or Cold Storage on load.
        // Solution is: add EMechLoadoutType::ColdStorageLoadout when moving to Cold Storage and remove it when moving to Active Bay, updating all enclosing byte lengths cleanly.
        output = ToggleMechColdStorageTag(output, targetGuid, setColdStorage: !moveToActive);

        Require(ParseOwnedMechs(output).Mechs.Any(m => m.GuidHex.Equals(guidHex,StringComparison.OrdinalIgnoreCase) && m.BaySlot == resultBay), "Mech move verification failed.");
        string backupPath = CreateBackupAndWriteAtomically(savePath, output, revision);

        string loc = resultBay > 0 ? $"Active Bay #{resultBay}" : "Cold Storage";
        return (backupPath, loc, resultBay);
    }

    private static byte[] RepairUntaggedColdStorageMechs(byte[] orig)
    {
        var activeGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int msl = IndexOfAscii(orig, "MechStorageList\0", 0);
        if (msl >= 0)
        {
            int p = msl + "MechStorageList\0".Length;
            if (ReadFString(orig, ref p) == "ArrayProperty" && p + 8 < orig.Length)
            {
                p += 8;
                _ = ReadFString(orig, ref p);
                p += 1;
                int slotCount = BitConverter.ToInt32(orig, p);
                p += 4;
                int cur = p;
                for (int i = 0; i < slotCount && i < 64 && cur < orig.Length; i++)
                {
                    int gp = IndexOfAscii(orig, "Guid\0", cur);
                    if (gp < 0) break;
                    int np = IndexOfAscii(orig, "None\0", gp);
                    if (np < 20) break;
                    byte[] gBytes = new byte[16];
                    Buffer.BlockCopy(orig, np - 20, gBytes, 0, 16);
                    if (!gBytes.All(b => b == 0))
                        activeGuids.Add(Convert.ToHexString(gBytes).ToLowerInvariant());
                    cur = np + 5;
                }
            }
        }

        var (mechs, _) = ParseOwnedMechs(orig);
        byte[] current = orig;
        foreach (var m in mechs)
        {
            if (string.IsNullOrWhiteSpace(m.GuidHex) || m.GuidHex.Length != 32) continue;
            if (activeGuids.Contains(m.GuidHex)) continue;
            byte[] g = Convert.FromHexString(m.GuidHex);
            current = ToggleMechColdStorageTag(current, g, setColdStorage: true);
        }
        return current;
    }

    private static int FindStructPropSizeOffset(byte[] data, string propName, int start, int end, out int payloadStart, out int payloadEnd)
    {
        payloadStart = -1;
        payloadEnd = -1;
        int pos = IndexOfAscii(data, propName + "\0", start);
        if (pos < start || pos >= end) return -1;
        int p = pos + propName.Length + 1;
        if (ReadFString(data, ref p) != "StructProperty" || p + 8 >= end) return -1;
        int sizeOff = p;
        ulong sz = BitConverter.ToUInt64(data, sizeOff);
        p += 8;
        _ = ReadFString(data, ref p); // struct type
        p += 17; // 16-byte guid + 1-byte flag
        if (p + (long)sz > end) return -1;
        payloadStart = p;
        payloadEnd = p + (int)sz;
        return sizeOff;
    }

    private static byte[] BuildYamlCounterweightSlotElement(int slotId)
    {
        byte[] stPat = PropStruct("PrimaryAssetType", "PrimaryAssetType", Concat(PropName("Name", "MWSlotTypeDataAsset"), FStr("None")));
        byte[] stPan = PropName("PrimaryAssetName", "YAML_VANILLA_COUNTERWEIGHT_SLOT");
        byte[] stId = PropStruct("SlotTypeAssetId", "SlotTypeDataAssetId", Concat(PropStruct("ID", "PrimaryAssetId", Concat(stPat, stPan, FStr("None"))), FStr("None")));

        byte[] eqPat = PropStruct("PrimaryAssetType", "PrimaryAssetType", Concat(PropName("Name", "MWAmmoDataAsset"), FStr("None")));
        byte[] eqPan = PropName("PrimaryAssetName", "YAML_VANILLA_UAVCOMPONENT");
        byte[] eqId = PropStruct("EquipmentId", "EquipmentDataAssetId", Concat(PropStruct("ID", "PrimaryAssetId", Concat(eqPat, eqPan, FStr("None"))), FStr("None")));
        byte[] eqData = PropStruct("EquipmentData", "EquipmentData", Concat(eqId, PropEnum("HealthState", "EMWHealthState", "EMWHealthState::Healthy"), FStr("None")));

        return Concat(PropInt32("SlotId", slotId), stId, eqData, FStr("None"));
    }

    private static void RepairDuplicateCenterTorsoSlotIds(byte[] data)
    {
        int ss = IndexOfAscii(data, "/Script/MechWarrior.MWSaveStateModel\0", 0);
        if (ss < 0) return;
        int mlw = IndexOfAscii(data, "MechLoadoutWrappers\0", ss);
        if (mlw < 0) return;
        int mp = mlw + "MechLoadoutWrappers\0".Length;
        if (ReadFString(data, ref mp) != "ArrayProperty" || mp + 8 >= data.Length) return;
        mp += 8;
        _ = ReadFString(data, ref mp);
        mp += 1;
        int count = BitConverter.ToInt32(data, mp);
        mp += 4;
        _ = ReadFString(data, ref mp);
        _ = ReadFString(data, ref mp);
        mp += 8;
        _ = ReadFString(data, ref mp);
        mp += 17;

        int cur = mp;
        for (int i = 0; i < count && i < 512 && cur < data.Length; i++)
        {
            int bd = IndexOfAscii(data, "ByteData\0", cur);
            if (bd < 0) break;
            int q = bd + "ByteData\0".Length;
            if (ReadFString(data, ref q) != "ArrayProperty" || q + 8 >= data.Length) break;
            q += 8;
            _ = ReadFString(data, ref q);
            q += 1;
            int blen = BitConverter.ToInt32(data, q);
            q += 4;
            int blobStart = q;
            int blobEnd = blobStart + blen;
            if (blen <= 0 || blobEnd > data.Length) break;
            cur = blobEnd;

            int mltPos = IndexOfAscii(data, "MarketLoadout", blobStart);
            if (mltPos >= blobStart && mltPos < blobEnd) continue;

            int ctPos = IndexOfAscii(data, "EMechParts::CenterTorso\0", blobStart);
            if (ctPos < blobStart || ctPos >= blobEnd) continue;
            int nextPart = IndexOfAscii(data, "EMechParts::", ctPos + 25);
            int ctEnd = (nextPart > ctPos && nextPart < blobEnd) ? nextPart : blobEnd;

            var seen = new HashSet<int>();
            var dupOffsets = new List<int>();
            int maxSid = -1;
            int scan = ctPos;
            while (scan < ctEnd)
            {
                int sidPos = IndexOfAscii(data, "SlotId\0", scan);
                if (sidPos < 0 || sidPos >= ctEnd) break;
                int ipPos = IndexOfAscii(data, "IntProperty\0", sidPos);
                if (ipPos >= sidPos && ipPos < Math.Min(ctEnd, sidPos + 40) && ipPos + 25 <= ctEnd)
                {
                    int valOff = ipPos + "IntProperty\0".Length + 9;
                    int val = BitConverter.ToInt32(data, valOff);
                    if (val > maxSid) maxSid = val;
                    if (!seen.Add(val)) dupOffsets.Add(valOff);
                }
                scan = sidPos + 7;
            }
            foreach (int off in dupOffsets)
            {
                maxSid++;
                WriteUInt32(data, off, unchecked((uint)maxSid));
            }
        }
    }

    private static byte[] RepairYamlCounterweightOnOwnedMechs(byte[] orig)
    {
        if (IndexOfAscii(orig, "YAML_VANILLA_COUNTERWEIGHT_SLOT\0", 0) < 0) return orig;

        byte[] current = orig;
        for (int pass = 0; pass < 128; pass++)
        {
            byte[]? next = InjectYamlCounterweightIntoFirstMissingOwnedMech(current);
            if (next == null) break;
            current = next;
        }
        return current;
    }

    private static byte[]? InjectYamlCounterweightIntoFirstMissingOwnedMech(byte[] orig)
    {
        int pmdName = IndexOfAscii(orig, "PersistentModelData\0", 0);
        if (pmdName < 0) return null;
        int pmdArr = IndexOfAscii(orig, "ArrayProperty\0", pmdName);
        if (pmdArr < 0) return null;
        int pmdOuterSizeOffset = pmdArr + "ArrayProperty\0".Length;
        ulong oldPmdOuter = BitConverter.ToUInt64(orig, pmdOuterSizeOffset);
        int p = pmdOuterSizeOffset + 8;
        _ = ReadFString(orig, ref p);
        p += 1;
        int pmdInnerCountOffset = p;
        uint oldPmdInner = BitConverter.ToUInt32(orig, pmdInnerCountOffset);

        int ssName = IndexOfAscii(orig, "SaveStateModel\0", pmdInnerCountOffset);
        if (ssName < 0) return null;
        int ssOp = IndexOfAscii(orig, "ObjectProperty\0", ssName);
        if (ssOp < 0) return null;
        int ssSizeOffset = ssOp + "ObjectProperty\0".Length;
        ulong oldSsSize = BitConverter.ToUInt64(orig, ssSizeOffset);

        int mlw = IndexOfAscii(orig, "MechLoadoutWrappers\0", ssSizeOffset);
        if (mlw < 0) return null;
        int mp = mlw + "MechLoadoutWrappers\0".Length;
        if (ReadFString(orig, ref mp) != "ArrayProperty") return null;
        int arrSizeOffset = mp;
        ulong oldArrSize = BitConverter.ToUInt64(orig, arrSizeOffset);
        mp += 8;
        _ = ReadFString(orig, ref mp);
        mp += 1;
        int count = BitConverter.ToInt32(orig, mp);
        mp += 4;
        _ = ReadFString(orig, ref mp);
        _ = ReadFString(orig, ref mp);
        int innerSizeOffset = mp;
        ulong oldInnerSize = BitConverter.ToUInt64(orig, innerSizeOffset);
        mp += 8;
        _ = ReadFString(orig, ref mp);
        mp += 17;

        int cur = mp;
        for (int i = 0; i < count && i < 512 && cur < orig.Length; i++)
        {
            int bd = IndexOfAscii(orig, "ByteData\0", cur);
            if (bd < 0) break;
            int q = bd + "ByteData\0".Length;
            if (ReadFString(orig, ref q) != "ArrayProperty" || q + 8 >= orig.Length) break;
            int bdOuterOffset = q;
            ulong oldBdOuter = BitConverter.ToUInt64(orig, bdOuterOffset);
            q += 8;
            _ = ReadFString(orig, ref q);
            q += 1;
            int bdInnerOffset = q;
            int oldBdInner = BitConverter.ToInt32(orig, bdInnerOffset);
            q += 4;
            int blobStart = q;
            int blobEnd = blobStart + oldBdInner;
            if (oldBdInner <= 0 || blobEnd > orig.Length) break;
            cur = blobEnd;

            int mltPos = IndexOfAscii(orig, "MarketLoadout", blobStart);
            if (mltPos >= blobStart && mltPos < blobEnd) continue;
            int uavPos = IndexOfAscii(orig, "YAML_VANILLA_COUNTERWEIGHT_SLOT\0", blobStart);
            if (uavPos >= blobStart && uavPos < blobEnd) continue;

            int mimSizeOff = FindStructPropSizeOffset(orig, "MarketItemMech", blobStart, blobEnd, out int mimStart, out int mimEnd);
            if (mimSizeOff < 0) continue;
            int itemSizeOff = FindStructPropSizeOffset(orig, "Item", mimStart, mimEnd, out int itemStart, out int itemEnd);
            if (itemSizeOff < 0) continue;
            int dataSizeOff = FindStructPropSizeOffset(orig, "ItemData", itemStart, itemEnd, out int dataStart, out int dataEnd);
            if (dataSizeOff < 0) continue;

            int eqSizeOff = FindStructPropSizeOffset(orig, "Equipment", dataStart, dataEnd, out int eqStart, out int eqEnd);
            if (eqSizeOff < 0)
            {
                // Case B: Stripped mech with no Equipment struct yet -> insert full Equipment struct right before ItemData's trailing None (9 bytes)
                int insertAt = dataEnd - 9;
                if (insertAt <= dataStart) continue;
                var ctPart = new List<StockMechPartEquip>
                {
                    new StockMechPartEquip
                    {
                        MechPartEnum = "EMechParts::CenterTorso",
                        SlottedEquipment = new List<StockMechEquipSlot>
                        {
                            new StockMechEquipSlot
                            {
                                SlotId = 0,
                                SlotTypeAssetType = "MWSlotTypeDataAsset",
                                SlotTypeName = "YAML_VANILLA_COUNTERWEIGHT_SLOT",
                                EquipAssetType = "MWAmmoDataAsset",
                                EquipId = "YAML_VANILLA_UAVCOMPONENT"
                            }
                        }
                    }
                };
                byte[] eqBytes = BuildMechLoadoutEquipment(ctPart);
                long delta = eqBytes.LongLength;
                byte[] res = new byte[orig.LongLength + delta];
                Buffer.BlockCopy(orig, 0, res, 0, insertAt);
                Buffer.BlockCopy(eqBytes, 0, res, insertAt, eqBytes.Length);
                Buffer.BlockCopy(orig, insertAt, res, insertAt + eqBytes.Length, orig.Length - insertAt);

                WriteUInt64(res, pmdOuterSizeOffset, checked((ulong)((long)oldPmdOuter + delta)));
                WriteUInt32(res, pmdInnerCountOffset, checked((uint)((long)oldPmdInner + delta)));
                WriteUInt64(res, ssSizeOffset, checked((ulong)((long)oldSsSize + delta)));
                WriteUInt64(res, arrSizeOffset, checked((ulong)((long)oldArrSize + delta)));
                WriteUInt64(res, innerSizeOffset, checked((ulong)((long)oldInnerSize + delta)));
                WriteUInt64(res, bdOuterOffset, checked((ulong)((long)oldBdOuter + delta)));
                WriteUInt32(res, bdInnerOffset, checked((uint)((long)oldBdInner + delta)));
                WriteUInt64(res, mimSizeOff, checked((ulong)((long)BitConverter.ToUInt64(orig, mimSizeOff) + delta)));
                WriteUInt64(res, itemSizeOff, checked((ulong)((long)BitConverter.ToUInt64(orig, itemSizeOff) + delta)));
                WriteUInt64(res, dataSizeOff, checked((ulong)((long)BitConverter.ToUInt64(orig, dataSizeOff) + delta)));
                return res;
            }

            // Case A: Outfitted mech that already has Equipment -> find MechPartEquipment array and append to CenterTorso SlottedEquipment
            int mpePos = IndexOfAscii(orig, "MechPartEquipment\0", eqStart);
            if (mpePos < eqStart || mpePos >= eqEnd) continue;
            int ep = mpePos + "MechPartEquipment\0".Length;
            if (ReadFString(orig, ref ep) != "ArrayProperty" || ep + 8 >= eqEnd) continue;
            int mpeOuterOff = ep;
            ulong oldMpeOuter = BitConverter.ToUInt64(orig, mpeOuterOff);
            ep += 8;
            _ = ReadFString(orig, ref ep);
            ep += 1;
            int mpeCountOff = ep;
            int mpeCount = BitConverter.ToInt32(orig, mpeCountOff);
            ep += 4;
            _ = ReadFString(orig, ref ep);
            _ = ReadFString(orig, ref ep);
            int mpeInnerOff = ep;
            ulong oldMpeInner = BitConverter.ToUInt64(orig, mpeInnerOff);
            ep += 8;
            _ = ReadFString(orig, ref ep);
            ep += 17;
            int mpeEnd = ep + (int)oldMpeInner;
            if (mpeEnd > eqEnd) continue;

            int ctEnumPos = IndexOfAscii(orig, "EMechParts::CenterTorso\0", ep);
            if (ctEnumPos >= ep && ctEnumPos < mpeEnd)
            {
                int sePos = IndexOfAscii(orig, "SlottedEquipment\0", ctEnumPos);
                if (sePos < ctEnumPos || sePos >= mpeEnd) continue;
                int sp = sePos + "SlottedEquipment\0".Length;
                if (ReadFString(orig, ref sp) != "ArrayProperty" || sp + 8 >= mpeEnd) continue;
                int seOuterOff = sp;
                ulong oldSeOuter = BitConverter.ToUInt64(orig, seOuterOff);
                sp += 8;
                _ = ReadFString(orig, ref sp);
                sp += 1;
                int seCountOff = sp;
                int seCount = BitConverter.ToInt32(orig, seCountOff);
                sp += 4;
                _ = ReadFString(orig, ref sp);
                _ = ReadFString(orig, ref sp);
                int seInnerOff = sp;
                ulong oldSeInner = BitConverter.ToUInt64(orig, seInnerOff);
                sp += 8;
                _ = ReadFString(orig, ref sp);
                sp += 17;
                int insertAt = sp + (int)oldSeInner;
                if (insertAt > mpeEnd) continue;

                // Issue/bug is: using seCount as SlotId collided with sparse existing CenterTorso SlotIds.
                // Solution is: scan all existing SlotId values in CenterTorso and assign maxSlotId + 1.
                int maxSid = -1;
                int scanP = sp;
                while (scanP < insertAt)
                {
                    int sidPos = IndexOfAscii(orig, "SlotId\0", scanP);
                    if (sidPos < 0 || sidPos >= insertAt) break;
                    int ipPos = IndexOfAscii(orig, "IntProperty\0", sidPos);
                    if (ipPos >= sidPos && ipPos < Math.Min(insertAt, sidPos + 40) && ipPos + 25 <= insertAt)
                    {
                        int v = BitConverter.ToInt32(orig, ipPos + "IntProperty\0".Length + 9);
                        if (v > maxSid) maxSid = v;
                    }
                    scanP = sidPos + 7;
                }
                byte[] slotElem = BuildYamlCounterweightSlotElement(maxSid + 1);
                long delta = slotElem.LongLength;
                byte[] res = new byte[orig.LongLength + delta];
                Buffer.BlockCopy(orig, 0, res, 0, insertAt);
                Buffer.BlockCopy(slotElem, 0, res, insertAt, slotElem.Length);
                Buffer.BlockCopy(orig, insertAt, res, insertAt + slotElem.Length, orig.Length - insertAt);

                WriteUInt64(res, pmdOuterSizeOffset, checked((ulong)((long)oldPmdOuter + delta)));
                WriteUInt32(res, pmdInnerCountOffset, checked((uint)((long)oldPmdInner + delta)));
                WriteUInt64(res, ssSizeOffset, checked((ulong)((long)oldSsSize + delta)));
                WriteUInt64(res, arrSizeOffset, checked((ulong)((long)oldArrSize + delta)));
                WriteUInt64(res, innerSizeOffset, checked((ulong)((long)oldInnerSize + delta)));
                WriteUInt64(res, bdOuterOffset, checked((ulong)((long)oldBdOuter + delta)));
                WriteUInt32(res, bdInnerOffset, checked((uint)((long)oldBdInner + delta)));
                WriteUInt64(res, mimSizeOff, checked((ulong)((long)BitConverter.ToUInt64(orig, mimSizeOff) + delta)));
                WriteUInt64(res, itemSizeOff, checked((ulong)((long)BitConverter.ToUInt64(orig, itemSizeOff) + delta)));
                WriteUInt64(res, dataSizeOff, checked((ulong)((long)BitConverter.ToUInt64(orig, dataSizeOff) + delta)));
                WriteUInt64(res, eqSizeOff, checked((ulong)((long)BitConverter.ToUInt64(orig, eqSizeOff) + delta)));
                WriteUInt64(res, mpeOuterOff, checked((ulong)((long)oldMpeOuter + delta)));
                WriteUInt64(res, mpeInnerOff, checked((ulong)((long)oldMpeInner + delta)));
                WriteUInt64(res, seOuterOff, checked((ulong)((long)oldSeOuter + delta)));
                WriteUInt32(res, seCountOff, checked((uint)(seCount + 1)));
                WriteUInt64(res, seInnerOff, checked((ulong)((long)oldSeInner + delta)));
                return res;
            }
            else
            {
                // Outfitted mech has Equipment on other parts but no CenterTorso part entry yet -> append a CenterTorso MechPartEquipment element
                byte[] slotElem = BuildYamlCounterweightSlotElement(0);
                byte[] slottedArr = BuildStructArrayProperty("SlottedEquipment", "MechLoadoutSlottedEquipment", 1, slotElem);
                byte[] partElem = Concat(PropEnum("MechPart", "EMechParts", "EMechParts::CenterTorso"), slottedArr, FStr("None"));
                long delta = partElem.LongLength;
                int insertAt = mpeEnd;
                byte[] res = new byte[orig.LongLength + delta];
                Buffer.BlockCopy(orig, 0, res, 0, insertAt);
                Buffer.BlockCopy(partElem, 0, res, insertAt, partElem.Length);
                Buffer.BlockCopy(orig, insertAt, res, insertAt + partElem.Length, orig.Length - insertAt);

                WriteUInt64(res, pmdOuterSizeOffset, checked((ulong)((long)oldPmdOuter + delta)));
                WriteUInt32(res, pmdInnerCountOffset, checked((uint)((long)oldPmdInner + delta)));
                WriteUInt64(res, ssSizeOffset, checked((ulong)((long)oldSsSize + delta)));
                WriteUInt64(res, arrSizeOffset, checked((ulong)((long)oldArrSize + delta)));
                WriteUInt64(res, innerSizeOffset, checked((ulong)((long)oldInnerSize + delta)));
                WriteUInt64(res, bdOuterOffset, checked((ulong)((long)oldBdOuter + delta)));
                WriteUInt32(res, bdInnerOffset, checked((uint)((long)oldBdInner + delta)));
                WriteUInt64(res, mimSizeOff, checked((ulong)((long)BitConverter.ToUInt64(orig, mimSizeOff) + delta)));
                WriteUInt64(res, itemSizeOff, checked((ulong)((long)BitConverter.ToUInt64(orig, itemSizeOff) + delta)));
                WriteUInt64(res, dataSizeOff, checked((ulong)((long)BitConverter.ToUInt64(orig, dataSizeOff) + delta)));
                WriteUInt64(res, eqSizeOff, checked((ulong)((long)BitConverter.ToUInt64(orig, eqSizeOff) + delta)));
                WriteUInt64(res, mpeOuterOff, checked((ulong)((long)oldMpeOuter + delta)));
                WriteUInt32(res, mpeCountOff, checked((uint)(mpeCount + 1)));
                WriteUInt64(res, mpeInnerOff, checked((ulong)((long)oldMpeInner + delta)));
                return res;
            }
        }
        return null;
    }

    private static byte[] ToggleMechColdStorageTag(byte[] orig, byte[] targetGuid, bool setColdStorage)
    {
        int pmdName = IndexOfAscii(orig, "PersistentModelData\0", 0);
        if (pmdName < 0) return orig;
        int pmdArr = IndexOfAscii(orig, "ArrayProperty\0", pmdName);
        if (pmdArr < 0) return orig;
        int pmdOuterSizeOffset = pmdArr + "ArrayProperty\0".Length;
        ulong oldPmdOuter = BitConverter.ToUInt64(orig, pmdOuterSizeOffset);
        int p = pmdOuterSizeOffset + 8;
        _ = ReadFString(orig, ref p);
        p += 1;
        int pmdInnerCountOffset = p;
        uint oldPmdInner = BitConverter.ToUInt32(orig, pmdInnerCountOffset);

        int ssName = IndexOfAscii(orig, "SaveStateModel\0", pmdInnerCountOffset);
        if (ssName < 0) return orig;
        int ssOp = IndexOfAscii(orig, "ObjectProperty\0", ssName);
        if (ssOp < 0) return orig;
        int ssSizeOffset = ssOp + "ObjectProperty\0".Length;
        ulong oldSsSize = BitConverter.ToUInt64(orig, ssSizeOffset);

        int mlw = IndexOfAscii(orig, "MechLoadoutWrappers\0", ssSizeOffset);
        if (mlw < 0) return orig;
        int mp = mlw + "MechLoadoutWrappers\0".Length;
        if (ReadFString(orig, ref mp) != "ArrayProperty") return orig;
        int arrSizeOffset = mp;
        ulong oldArrSize = BitConverter.ToUInt64(orig, arrSizeOffset);
        mp += 8;
        _ = ReadFString(orig, ref mp);
        mp += 1;
        int count = BitConverter.ToInt32(orig, mp);
        mp += 4;
        _ = ReadFString(orig, ref mp);
        _ = ReadFString(orig, ref mp);
        int innerSizeOffset = mp;
        ulong oldInnerSize = BitConverter.ToUInt64(orig, innerSizeOffset);
        mp += 8;
        _ = ReadFString(orig, ref mp);
        mp += 17;

        int cur = mp;
        for (int i = 0; i < count && i < 512 && cur < orig.Length; i++)
        {
            int bd = IndexOfAscii(orig, "ByteData\0", cur);
            if (bd < 0) break;
            int q = bd + "ByteData\0".Length;
            if (ReadFString(orig, ref q) != "ArrayProperty" || q + 8 >= orig.Length) break;
            int bdOuterOffset = q;
            ulong oldBdOuter = BitConverter.ToUInt64(orig, bdOuterOffset);
            q += 8;
            _ = ReadFString(orig, ref q);
            q += 1;
            int bdInnerOffset = q;
            int oldBdInner = BitConverter.ToInt32(orig, bdInnerOffset);
            q += 4;
            int blobStart = q;
            int blobEnd = blobStart + oldBdInner;
            if (oldBdInner <= 0 || blobEnd > orig.Length) break;
            cur = blobEnd;

            int gp = IndexOfAscii(orig, "Guid\0", blobStart);
            if (gp < blobStart || gp >= blobEnd) continue;
            int np = IndexOfAscii(orig, "None\0", gp);
            if (np < blobStart + 20 || np >= blobEnd) continue;
            bool match = true;
            for (int k = 0; k < 16; k++)
            {
                if (orig[np - 20 + k] != targetGuid[k]) { match = false; break; }
            }
            if (!match) continue;

            byte[] tagBytes = PropEnum("MechLoadoutType", "EMechLoadoutType", "EMechLoadoutType::ColdStorageLoadout");
            int existingTag = IndexOfAscii(orig, "MechLoadoutType\0", blobStart);
            bool hasColdTag = existingTag >= blobStart && existingTag < blobEnd &&
                              IndexOfAscii(orig, "EMechLoadoutType::ColdStorageLoadout\0", existingTag) is int ct && ct >= existingTag && ct < blobEnd;

            if (setColdStorage && !hasColdTag)
            {
                long delta = tagBytes.LongLength;
                byte[] res = new byte[orig.LongLength + delta];
                Buffer.BlockCopy(orig, 0, res, 0, blobStart);
                Buffer.BlockCopy(tagBytes, 0, res, blobStart, tagBytes.Length);
                Buffer.BlockCopy(orig, blobStart, res, blobStart + tagBytes.Length, orig.Length - blobStart);
                WriteUInt64(res, pmdOuterSizeOffset, checked((ulong)((long)oldPmdOuter + delta)));
                WriteUInt32(res, pmdInnerCountOffset, checked((uint)((long)oldPmdInner + delta)));
                WriteUInt64(res, ssSizeOffset, checked((ulong)((long)oldSsSize + delta)));
                WriteUInt64(res, arrSizeOffset, checked((ulong)((long)oldArrSize + delta)));
                WriteUInt64(res, innerSizeOffset, checked((ulong)((long)oldInnerSize + delta)));
                WriteUInt64(res, bdOuterOffset, checked((ulong)((long)oldBdOuter + delta)));
                WriteUInt32(res, bdInnerOffset, checked((uint)((long)oldBdInner + delta)));
                return res;
            }
            if (!setColdStorage && hasColdTag)
            {
                int removeStart = existingTag - 4;
                int removeEnd = IndexOfAscii(orig, "EMechLoadoutType::ColdStorageLoadout\0", existingTag) + "EMechLoadoutType::ColdStorageLoadout\0".Length;
                if (removeStart < blobStart || removeEnd > blobEnd || removeEnd <= removeStart) return orig;
                long delta = -(long)(removeEnd - removeStart);
                byte[] res = new byte[orig.LongLength + delta];
                Buffer.BlockCopy(orig, 0, res, 0, removeStart);
                Buffer.BlockCopy(orig, removeEnd, res, removeStart, orig.Length - removeEnd);
                WriteUInt64(res, pmdOuterSizeOffset, checked((ulong)((long)oldPmdOuter + delta)));
                WriteUInt32(res, pmdInnerCountOffset, checked((uint)((long)oldPmdInner + delta)));
                WriteUInt64(res, ssSizeOffset, checked((ulong)((long)oldSsSize + delta)));
                WriteUInt64(res, arrSizeOffset, checked((ulong)((long)oldArrSize + delta)));
                WriteUInt64(res, innerSizeOffset, checked((ulong)((long)oldInnerSize + delta)));
                WriteUInt64(res, bdOuterOffset, checked((ulong)((long)oldBdOuter + delta)));
                WriteUInt32(res, bdInnerOffset, checked((uint)((long)oldBdInner + delta)));
                return res;
            }
            return orig;
        }
        return orig;
    }

    public static (string BackupPath, string RemovedAssetId) DeleteMechFromSave(string savePath, string guidHex, string revision)
    {
        if (string.IsNullOrWhiteSpace(savePath) || !File.Exists(savePath))
            throw new FileNotFoundException("Save file not found.", savePath);
        if (string.IsNullOrWhiteSpace(guidHex) || guidHex.Length != 32)
            throw new InvalidDataException("Invalid Mech GUID.");

        byte[] targetGuid = Convert.FromHexString(guidHex);
        byte[] orig = File.ReadAllBytes(savePath);
        CheckInput(savePath, orig, revision);

        Require(ParseOwnedMechs(orig).Mechs.Count(m => m.GuidHex.Equals(guidHex,StringComparison.OrdinalIgnoreCase)) == 1, "Expected one owned mech.");
        int pmdName = IndexOfAscii(orig, "PersistentModelData\0", 0);
        if (pmdName < 0) throw new InvalidDataException("Not a valid MW5 save file (missing PersistentModelData).");
        int pmdArr = IndexOfAscii(orig, "ArrayProperty\0", pmdName);
        if (pmdArr < 0) throw new InvalidDataException("Invalid PersistentModelData header.");
        int pmdOuterSizeOffset = pmdArr + "ArrayProperty\0".Length;
        ulong oldPmdOuter = BitConverter.ToUInt64(orig, pmdOuterSizeOffset);
        int p = pmdOuterSizeOffset + 8;
        _ = ReadFString(orig, ref p);
        p += 1;
        int pmdInnerCountOffset = p;
        uint oldPmdInner = BitConverter.ToUInt32(orig, pmdInnerCountOffset);

        int ssName = IndexOfAscii(orig, "SaveStateModel\0", pmdInnerCountOffset);
        if (ssName < 0) throw new InvalidDataException("SaveStateModel not found.");
        int ssOp = IndexOfAscii(orig, "ObjectProperty\0", ssName);
        int ssSizeOffset = ssOp + "ObjectProperty\0".Length;
        ulong oldSsSize = BitConverter.ToUInt64(orig, ssSizeOffset);

        int mlw = IndexOfAscii(orig, "MechLoadoutWrappers\0", ssSizeOffset);
        if (mlw < 0) throw new InvalidDataException("MechLoadoutWrappers not found.");
        int mp = mlw + "MechLoadoutWrappers\0".Length;
        _ = ReadFString(orig, ref mp); // ArrayProperty
        int arrSizeOffset = mp;
        ulong oldArrSize = BitConverter.ToUInt64(orig, arrSizeOffset);
        mp += 8;
        _ = ReadFString(orig, ref mp); // StructProperty
        mp += 1;
        int countOffset = mp;
        int oldCount = BitConverter.ToInt32(orig, countOffset);
        mp += 4;
        _ = ReadFString(orig, ref mp); // MechLoadoutWrappers
        _ = ReadFString(orig, ref mp); // StructProperty
        int innerSizeOffset = mp;
        ulong oldInnerSize = BitConverter.ToUInt64(orig, innerSizeOffset);
        mp += 8;
        _ = ReadFString(orig, ref mp); // ActorSaveData
        mp += 17;

        int elemEndAll = mp + (int)oldInnerSize;
        int cur = mp;
        int matchStart = -1;
        int matchEnd = -1;
        string removedAssetId = "";

        for (int i = 0; i < oldCount && cur < elemEndAll; i++)
        {
            int elemStart = cur;
            int bd = IndexOfAscii(orig, "ByteData\0", elemStart);
            if (bd < 0 || bd >= elemEndAll) break;
            int q = bd + "ByteData\0".Length;
            _ = ReadFString(orig, ref q); // ArrayProperty
            q += 8;
            _ = ReadFString(orig, ref q); // ByteProperty
            q += 1;
            int byteLen = BitConverter.ToInt32(orig, q);
            q += 4;
            int blobStart = q;
            int blobEnd = q + byteLen;
            // Element ends after trailing FString("None") = 4 + 5 = 9 bytes
            int elemEnd = blobEnd;
            string endTag = ReadFString(orig, ref elemEnd);
            if (endTag != "None")
            {
                int npTail = IndexOfAscii(orig, "None\0", blobEnd);
                elemEnd = (npTail >= blobEnd) ? npTail + 5 : blobEnd + 9;
            }
            cur = elemEnd;

            int gp = IndexOfAscii(orig, "Guid\0", blobStart);
            if (gp >= blobStart && gp < blobEnd)
            {
                int np = IndexOfAscii(orig, "None\0", gp);
                if (np >= blobStart + 20 && np < blobEnd)
                {
                    bool isMatch = true;
                    for (int k = 0; k < 16; k++)
                    {
                        if (orig[np - 20 + k] != targetGuid[k]) { isMatch = false; break; }
                    }
                    if (isMatch)
                    {
                        matchStart = elemStart;
                        matchEnd = elemEnd;
                        int mda = IndexOfAscii(orig, "MWMechDataAsset\0", blobStart);
                        if (mda >= blobStart && mda < blobEnd)
                        {
                            int pan = IndexOfAscii(orig, "PrimaryAssetName\0", mda);
                            if (pan >= mda && pan < blobEnd)
                            {
                                int r = pan + "PrimaryAssetName\0".Length;
                                _ = ReadFString(orig, ref r);
                                r += 9;
                                removedAssetId = ReadFString(orig, ref r);
                            }
                        }
                        break;
                    }
                }
            }
        }

        if (matchStart < 0 || matchEnd <= matchStart)
            throw new InvalidDataException("Mech not found in save file.");

        long removedLen = matchEnd - matchStart;
        byte[] output = new byte[orig.LongLength - removedLen];
        Buffer.BlockCopy(orig, 0, output, 0, matchStart);
        Buffer.BlockCopy(orig, matchEnd, output, matchStart, orig.Length - matchEnd);

        // Update all 5 size/count headers
        WriteUInt64(output, pmdOuterSizeOffset, checked((ulong)((long)oldPmdOuter - removedLen)));
        WriteUInt32(output, pmdInnerCountOffset, checked((uint)((long)oldPmdInner - removedLen)));
        WriteUInt64(output, ssSizeOffset, checked((ulong)((long)oldSsSize - removedLen)));
        WriteUInt64(output, arrSizeOffset, checked((ulong)((long)oldArrSize - removedLen)));
        WriteUInt32(output, countOffset, checked((uint)(oldCount - 1)));
        WriteUInt64(output, innerSizeOffset, checked((ulong)((long)oldInnerSize - removedLen)));

        // Also clear its GUID from MWMechStorageModel -> MechStorageList if it was in an Active Bay
        int msl = IndexOfAscii(output, "MechStorageList\0", 0);
        if (msl >= 0 && msl < ssSizeOffset)
        {
            int sp = msl + "MechStorageList\0".Length;
            _ = ReadFString(output, ref sp);
            sp += 8;
            _ = ReadFString(output, ref sp);
            sp += 1;
            int slotCount = BitConverter.ToInt32(output, sp);
            sp += 4;
            int sCur = sp;
            for (int i = 0; i < slotCount && i < 64 && sCur < ssSizeOffset; i++)
            {
                int gp = IndexOfAscii(output, "Guid\0", sCur);
                if (gp < 0 || gp >= ssSizeOffset) break;
                int np = IndexOfAscii(output, "None\0", gp);
                if (np < 20 || np >= ssSizeOffset) break;
                int guidOff = np - 20;
                bool isMatch = true;
                for (int k = 0; k < 16; k++)
                {
                    if (output[guidOff + k] != targetGuid[k]) { isMatch = false; break; }
                }
                if (isMatch)
                {
                    Array.Clear(output, guidOff, 16);
                    break;
                }
                sCur = np + 5;
            }
        }

        Require(!ParseOwnedMechs(output).Mechs.Any(m => m.GuidHex.Equals(guidHex,StringComparison.OrdinalIgnoreCase)), "Mech deletion failed.");
        string backupPath = CreateBackupAndWriteAtomically(savePath, output, revision);

        return (backupPath, removedAssetId);
    }

    private static byte[]? ExtractFirstSkinCustomizationProp(byte[] data, int searchStart, int searchEnd)
    {
        int sk = IndexOfAscii(data, "SkinCustomization\0", searchStart);
        if (sk < searchStart + 4 || sk >= searchEnd) return null;
        int propStart = sk - 4; // 4-byte FString length prefix before "SkinCustomization\0"
        int p = sk + "SkinCustomization\0".Length;
        string pType = ReadFString(data, ref p);
        if (pType != "StructProperty" || p + 8 >= searchEnd) return null;
        ulong sz = BitConverter.ToUInt64(data, p); p += 8;
        _ = ReadFString(data, ref p); // UnitSkinCustomization
        p += 17; // 16-byte guid + 1-byte flag
        int propEnd = p + (int)sz;
        if (propEnd <= propStart || propEnd > searchEnd || propEnd - propStart > 4096) return null;
        byte[] copy = new byte[propEnd - propStart];
        Buffer.BlockCopy(data, propStart, copy, 0, copy.Length);
        return copy;
    }

    private static byte[] BuildMechActorSaveData(byte[] guid16, StockMechBlueprint bp, string ownerPath, byte[]? skinPropBytes, bool coldStorage = true)
    {
        byte[] itemId = PropStruct("ItemId", "ItemId", Concat(PropStruct("Value", "Guid", guid16), FStr("None")));
        byte[] mechPat = PropStruct("PrimaryAssetType", "PrimaryAssetType", Concat(PropName("Name", "MWMechDataAsset"), FStr("None")));
        byte[] mechPan = PropName("PrimaryAssetName", bp.MechAssetId);
        byte[] mechPaid = PropStruct("ID", "PrimaryAssetId", Concat(mechPat, mechPan, FStr("None")));
        byte[] mechDataAssetId = PropStruct("MechDataAssetId", "MechDataAssetId", Concat(mechPaid, FStr("None")));

        byte[] curStruct = BuildPartsHealthStruct("CurrentStructure", bp.Structure);
        byte[] curArmor = BuildPartsHealthStruct("CurrentArmor", bp.Armor);
        byte[] curRear = BuildRearArmorStruct("CurrentRearArmor", bp.RearArmor);
        byte[] instArmor = BuildPartsHealthStruct("InstalledArmor", bp.Armor);
        byte[] instRear = BuildRearArmorStruct("InstalledRearArmor", bp.RearArmor);

        var loadoutParts = new List<byte[]> { mechDataAssetId };
        if (skinPropBytes != null && skinPropBytes.Length > 0) loadoutParts.Add(skinPropBytes);
        loadoutParts.Add(curStruct);
        loadoutParts.Add(curArmor);
        loadoutParts.Add(curRear);
        loadoutParts.Add(instArmor);
        loadoutParts.Add(instRear);

        if (bp.Weapons.Count > 0)
        {
            loadoutParts.Add(BuildInstalledWeaponsArray(bp.Weapons));
        }
        if (bp.PartEquipment.Count > 0)
        {
            loadoutParts.Add(BuildMechLoadoutEquipment(bp.PartEquipment));
        }
        loadoutParts.Add(FStr("None"));

        byte[] itemData = PropStruct("ItemData", "MechLoadout", Concat(loadoutParts.ToArray()));
        byte[] itemMech = PropStruct("Item", "ItemMech", Concat(itemId, itemData, FStr("None")));
        byte[] marketItemMech = PropStruct("MarketItemMech", "MarketItemMech", Concat(itemMech, FStr("None")));
        byte[] ownerProp = PropObject("Owner", ownerPath);
        // Issue/bug is: omitting MechLoadoutType caused MW5 to default added mechs to PlayerLoadout (Active MechBay), which dropped stripped mechs into Active Bays and triggered Cannot Create Work Order errors.
        // Solution is: write MechLoadoutType = EMechLoadoutType::ColdStorageLoadout before MarketItemMech so MW5 keeps added mechs in Cold Storage.
        byte[] byteDataContent = coldStorage
            ? Concat(PropEnum("MechLoadoutType", "EMechLoadoutType", "EMechLoadoutType::ColdStorageLoadout"), marketItemMech, ownerProp, FStr("None"))
            : Concat(marketItemMech, ownerProp, FStr("None"));

        byte[] byteDataArr = Concat(
            FStr("ByteData"),
            FStr("ArrayProperty"),
            BitConverter.GetBytes((ulong)(byteDataContent.Length + 4)),
            FStr("ByteProperty"),
            new byte[] { 0 },
            BitConverter.GetBytes(byteDataContent.Length),
            byteDataContent
        );

        byte[] actorClassProp = PropObject("ActorClass", "/Script/MechWarrior.MWMechLoadoutWrapper");
        return Concat(actorClassProp, byteDataArr, FStr("None"));
    }

    private static byte[] BuildPartsHealthStruct(string propName, float[] vals)
    {
        float V(int idx) => (vals != null && idx < vals.Length && vals[idx] > 0f) ? vals[idx] : 16f;
        return PropStruct(propName, "MechPartsHealth", Concat(
            PropFloat("Head", V(0)),
            PropFloat("CenterTorso", V(1)),
            PropFloat("LeftTorso", V(2)),
            PropFloat("RightTorso", V(3)),
            PropFloat("LeftArm", V(4)),
            PropFloat("RightArm", V(5)),
            PropFloat("LeftLeg", V(6)),
            PropFloat("RightLeg", V(7)),
            FStr("None")
        ));
    }

    private static byte[] BuildRearArmorStruct(string propName, float[] vals)
    {
        float V(int idx) => (vals != null && idx < vals.Length && vals[idx] >= 0f) ? vals[idx] : 8f;
        return PropStruct(propName, "MechRearArmorValues", Concat(
            PropFloat("CenterTorsoRear", V(0)),
            PropFloat("LeftTorsoRear", V(1)),
            PropFloat("RightTorsoRear", V(2)),
            FStr("None")
        ));
    }

    private static byte[] BuildInstalledWeaponsArray(List<StockMechWeaponSlot> weapons)
    {
        using var elems = new MemoryStream();
        foreach (var w in weapons)
        {
            byte[] pat = PropStruct("PrimaryAssetType", "PrimaryAssetType", Concat(PropName("Name", string.IsNullOrWhiteSpace(w.AssetType) ? "MWProjectileWeaponDataAsset" : w.AssetType), FStr("None")));
            byte[] pan = PropName("PrimaryAssetName", w.WeaponId);
            byte[] paid = PropStruct("ID", "PrimaryAssetId", Concat(pat, pan, FStr("None")));
            byte[] wid = PropStruct("WeaponId", "WeaponDataAssetId", Concat(paid, FStr("None")));
            byte[] health = PropEnum("HealthState", "EMWHealthState", "EMWHealthState::Healthy");
            byte[] wData = PropStruct("WeaponData", "WeaponData", Concat(wid, health, FStr("None")));
            byte[] elem = Concat(PropName("HardpointSlotID", w.HardpointSlotId), wData, FStr("None"));
            WriteBytes(elems, elem);
        }
        return BuildStructArrayProperty("InstalledWeapons", "MechLoadoutWeapons", weapons.Count, elems.ToArray());
    }

    private static byte[] BuildMechLoadoutEquipment(List<StockMechPartEquip> parts)
    {
        using var partElems = new MemoryStream();
        foreach (var part in parts)
        {
            using var slotElems = new MemoryStream();
            foreach (var s in part.SlottedEquipment)
            {
                byte[] stPat = PropStruct("PrimaryAssetType", "PrimaryAssetType", Concat(PropName("Name", string.IsNullOrWhiteSpace(s.SlotTypeAssetType) ? "MWSlotTypeDataAsset" : s.SlotTypeAssetType), FStr("None")));
                byte[] stPan = PropName("PrimaryAssetName", string.IsNullOrWhiteSpace(s.SlotTypeName) ? "General_SlotType" : s.SlotTypeName);
                byte[] stId = PropStruct("SlotTypeAssetId", "SlotTypeDataAssetId", Concat(PropStruct("ID", "PrimaryAssetId", Concat(stPat, stPan, FStr("None"))), FStr("None")));

                byte[] eqPat = PropStruct("PrimaryAssetType", "PrimaryAssetType", Concat(PropName("Name", string.IsNullOrWhiteSpace(s.EquipAssetType) ? "MWEquipmentDataAsset" : s.EquipAssetType), FStr("None")));
                byte[] eqPan = PropName("PrimaryAssetName", s.EquipId);
                byte[] eqId = PropStruct("EquipmentId", "EquipmentDataAssetId", Concat(PropStruct("ID", "PrimaryAssetId", Concat(eqPat, eqPan, FStr("None"))), FStr("None")));
                byte[] eqData = PropStruct("EquipmentData", "EquipmentData", Concat(eqId, PropEnum("HealthState", "EMWHealthState", "EMWHealthState::Healthy"), FStr("None")));

                byte[] slotElem = Concat(PropInt32("SlotId", s.SlotId), stId, eqData, FStr("None"));
                WriteBytes(slotElems, slotElem);
            }
            byte[] slottedArr = BuildStructArrayProperty("SlottedEquipment", "MechLoadoutSlottedEquipment", part.SlottedEquipment.Count, slotElems.ToArray());
            byte[] partElem = Concat(PropEnum("MechPart", "EMechParts", part.MechPartEnum), slottedArr, FStr("None"));
            WriteBytes(partElems, partElem);
        }
        byte[] mpeArr = BuildStructArrayProperty("MechPartEquipment", "MechLoadoutPartEquipment", parts.Count, partElems.ToArray());
        return PropStruct("Equipment", "MechLoadoutEquipment", Concat(mpeArr, FStr("None")));
    }

    private static byte[] BuildStructArrayProperty(string propName, string elemStructName, int count, byte[] elemBytes)
    {
        using var arrPayload = new MemoryStream();
        WriteBytes(arrPayload, BitConverter.GetBytes(count));
        WriteBytes(arrPayload, FStr(propName));
        WriteBytes(arrPayload, FStr("StructProperty"));
        WriteBytes(arrPayload, BitConverter.GetBytes((ulong)elemBytes.Length));
        WriteBytes(arrPayload, FStr(elemStructName));
        WriteBytes(arrPayload, ZeroGuid16);
        arrPayload.WriteByte(0);
        WriteBytes(arrPayload, elemBytes);
        byte[] arrBytes = arrPayload.ToArray();
        return Concat(FStr(propName), FStr("ArrayProperty"), BitConverter.GetBytes((ulong)arrBytes.Length), FStr("StructProperty"), new byte[] { 0 }, arrBytes);
    }

    private static byte[] PropFloat(string name, float val) => Concat(FStr(name), FStr("FloatProperty"), BitConverter.GetBytes((ulong)4), new byte[] { 0 }, BitConverter.GetBytes(val));
    private static byte[] PropObject(string name, string objPath) { byte[] v = FStr(objPath); return Concat(FStr(name), FStr("ObjectProperty"), BitConverter.GetBytes((ulong)v.Length), new byte[] { 0 }, v); }

    private static (int Start, int End, int MaxCount) GetPilotRosterBounds(byte[] data)
    {
        // Issue/bug is: when PilotsForHire is absent, scanning to MWToiModel walked past PilotRoster into TrainingComplete (Pilot Academy) records and showed unnamed 6/6 pilots.
        // Solution is: parse the exact GVAS ArrayProperty byte size and element count of PilotRoster so only hired roster pilots are ever read or patched.
        int rmStart = IndexOfAscii(data, "/Script/MechWarrior.MWRosterModel\0", 0);
        if (rmStart < 0) return (-1, -1, 0);
        int rosterStart = IndexOfAscii(data, "PilotRoster\0", rmStart);
        if (rosterStart > rmStart)
        {
            int p = rosterStart + "PilotRoster\0".Length;
            string pType = ReadFString(data, ref p);
            if (pType == "ArrayProperty" && p + 8 < data.Length)
            {
                ulong arrSize = BitConverter.ToUInt64(data, p); p += 8;
                _ = ReadFString(data, ref p); // StructProperty
                p += 1; // null separator
                if (p + 4 <= data.Length && arrSize > 0 && arrSize < 4_000_000)
                {
                    int elemCount = (int)BitConverter.ToUInt32(data, p);
                    int arrEnd = (int)Math.Min((long)data.Length, p + (long)arrSize);
                    return (p, arrEnd, Math.Clamp(elemCount, 0, 128));
                }
            }
            rmStart = rosterStart;
        }
        int rmEnd = IndexOfAscii(data, "TrainingComplete\0", rmStart);
        int pfh = IndexOfAscii(data, "PilotsForHire\0", rmStart);
        if (pfh > rmStart && (rmEnd < rmStart || pfh < rmEnd)) rmEnd = pfh;
        if (rmEnd < rmStart) rmEnd = IndexOfAscii(data, "/Script/MechWarrior.MWToiModel\0", rmStart);
        if (rmEnd < rmStart) rmEnd = Math.Min(data.Length, rmStart + 128000);
        return (rmStart, rmEnd, 128);
    }

    private static List<int> GetPilotSkillSetPositions(byte[] data, int rmStart, int rmEnd, int maxCount)
    {
        var positions = new List<int>();
        if (rmStart < 0 || rmEnd <= rmStart || maxCount <= 0) return positions;
        int searchPos = rmStart;
        while (searchPos < rmEnd && positions.Count < maxCount)
        {
            int ssPos = IndexOfAscii(data, "PilotSkillSet\0", searchPos);
            if (ssPos < 0 || ssPos >= rmEnd) break;
            positions.Add(ssPos);
            searchPos = ssPos + "PilotSkillSet\0".Length + 17;
        }
        return positions;
    }

    private static void ParsePilotTraitsAndQuirksInSlice(byte[] data, int sliceStart, int sliceEnd, SavePilotDto pilot)
    {
        // Issue/bug is: pilot traits (PilotTraits) and PilotOverhaul quirk tags (Attributes GameplayTagContainer) were ignored when decoding pilots.
        // Solution is: parse both properties strictly within the pilot's [sliceStart, sliceEnd) window and separate editable PilotQuirk.Quirks.* tags from system logic tags.
        if (sliceStart < 0 || sliceEnd <= sliceStart || sliceEnd > data.Length) return;

        int ptPos = IndexOfAscii(data, "PilotTraits\0", sliceStart);
        if (ptPos >= sliceStart && ptPos < sliceEnd)
        {
            int q = ptPos + "PilotTraits\0".Length;
            if (ReadFString(data, ref q) == "ArrayProperty" && q + 8 <= sliceEnd)
            {
                ulong arrSize = BitConverter.ToUInt64(data, q); q += 8;
                string elemType = ReadFString(data, ref q);
                q += 1;
                if (elemType == "StructProperty" && q + 4 <= sliceEnd && arrSize <= (ulong)(sliceEnd - q))
                {
                    uint cnt = BitConverter.ToUInt32(data, q); q += 4;
                    if (cnt > 0 && cnt <= 256)
                    {
                        _ = ReadFString(data, ref q); // PilotTraits
                        string innerType = ReadFString(data, ref q);
                        if (innerType == "StructProperty" && q + 8 <= sliceEnd)
                        {
                            ulong innerSz = BitConverter.ToUInt64(data, q); q += 8;
                            string structType = ReadFString(data, ref q);
                            q += 17;
                            if (structType == "PilotTraitDataAssetId" && q <= sliceEnd && innerSz <= (ulong)(sliceEnd - q))
                            {
                                int endE = q + (int)innerSz;
                                int cur = q;
                                while (cur < endE)
                                {
                                    int pan = IndexOfAscii(data, "PrimaryAssetName\0", cur);
                                    if (pan < 0 || pan >= endE) break;
                                    int r = pan + "PrimaryAssetName\0".Length;
                                    if (ReadFString(data, ref r) == "NameProperty" && r + 9 <= endE)
                                    {
                                        r += 9;
                                        string val = ReadFString(data, ref r);
                                        if (!string.IsNullOrWhiteSpace(val) && val != "None" && !pilot.Traits.Contains(val, StringComparer.OrdinalIgnoreCase))
                                        {
                                            pilot.Traits.Add(val);
                                        }
                                        cur = r;
                                    }
                                    else
                                    {
                                        cur = pan + 17;
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        int attrPos = IndexOfAscii(data, "Attributes\0", sliceStart);
        if (attrPos >= sliceStart && attrPos < sliceEnd)
        {
            int q = attrPos + "Attributes\0".Length;
            if (ReadFString(data, ref q) == "StructProperty" && q + 8 <= sliceEnd)
            {
                ulong attrSz = BitConverter.ToUInt64(data, q); q += 8;
                string structType = ReadFString(data, ref q);
                q += 17;
                if (structType == "GameplayTagContainer" && q + 4 <= sliceEnd && attrSz >= 4 && attrSz <= (ulong)(sliceEnd - q))
                {
                    int attrEnd = q + (int)attrSz;
                    uint tagCount = BitConverter.ToUInt32(data, q); q += 4;
                    if (tagCount <= 512)
                    {
                        for (uint i = 0; i < tagCount && q < attrEnd; i++)
                        {
                            string tag = ReadFString(data, ref q);
                            if (string.IsNullOrWhiteSpace(tag)) continue;
                            if (tag.StartsWith("PilotQuirk.Quirks.", StringComparison.OrdinalIgnoreCase))
                            {
                                if (!pilot.Quirks.Contains(tag, StringComparer.OrdinalIgnoreCase))
                                    pilot.Quirks.Add(tag);
                            }
                            else if (tag.StartsWith("PilotQuirk.Logic.", StringComparison.OrdinalIgnoreCase)
                                  || tag.StartsWith("PilotPersona.Use.", StringComparison.OrdinalIgnoreCase)
                                  || tag.StartsWith("PilotPersona.SkillLevel.", StringComparison.OrdinalIgnoreCase))
                            {
                                if (!pilot.SystemTags.Contains(tag, StringComparer.OrdinalIgnoreCase))
                                    pilot.SystemTags.Add(tag);
                            }
                        }
                    }
                }
            }
        }
    }

    private static string ExtractPortraitIdBefore(byte[] data, int winStart, int winEnd)
    {
        // Issue/bug is: pilot PortraitAssetId (MWPortraitAsset PrimaryAssetName) was not decoded from PilotRoster.
        // Solution is: locate the last PortraitAssetId StructProperty preceding PilotSkillSet within the pilot's slice and extract its PrimaryAssetName.
        if (winStart < 0 || winEnd <= winStart || winEnd > data.Length) return "";
        int pos = IndexOfAscii(data, "PortraitAssetId\0", winStart);
        if (pos < winStart || pos >= winEnd) return "";
        int q = pos + "PortraitAssetId\0".Length;
        if (ReadFString(data, ref q) != "StructProperty" || q + 8 > winEnd) return "";
        ulong sz = BitConverter.ToUInt64(data, q); q += 8;
        if (ReadFString(data, ref q) != "PortraitAssetId") return "";
        q += 17;
        long endLong = q + (long)sz;
        if (endLong > winEnd) return "";
        int pan = IndexOfAscii(data, "PrimaryAssetName\0", q);
        if (pan < q || pan >= (int)endLong) return "";
        int r = pan + "PrimaryAssetName\0".Length;
        if (ReadFString(data, ref r) != "NameProperty" || r + 9 > (int)endLong) return "";
        r += 9;
        string val = ReadFString(data, ref r);
        return string.IsNullOrWhiteSpace(val) || val == "None" ? "" : val;
    }

    private static List<SavePilotDto> ParsePilots(byte[] data)
    {
        var pilots = new List<SavePilotDto>();
        var (rmStart, rmEnd, maxCount) = GetPilotRosterBounds(data);
        if (rmStart < 0 || rmEnd <= rmStart || maxCount <= 0) return pilots;

        var ssPositions = GetPilotSkillSetPositions(data, rmStart, rmEnd, maxCount);
        for (int idx = 0; idx < ssPositions.Count; idx++)
        {
            int ssPos = ssPositions[idx];
            int prevBoundary = idx == 0 ? rmStart : ssPositions[idx - 1];
            int sliceEnd = (idx + 1 < ssPositions.Count) ? ssPositions[idx + 1] : rmEnd;

            string callsign = ExtractPilotNameBefore(data, Math.Max(prevBoundary, ssPos - 2400), ssPos, idx);
            string portraitId = ExtractPortraitIdBefore(data, prevBoundary, ssPos);
            int p = ssPos + "PilotSkillSet\0".Length + 17; // 16-byte guid + 1-byte flag

            var pilot = new SavePilotDto
            {
                Index = idx,
                Callsign = callsign,
                IsPlayer = idx == 0 || callsign.Equals("MASON", StringComparison.OrdinalIgnoreCase),
                PortraitId = portraitId
            };

            for (int k = 0; k < 10 && p < sliceEnd - 4; k++)
            {
                string skName = ReadFString(data, ref p);
                if (string.IsNullOrEmpty(skName) || skName == "None") break;
                string skType = ReadFString(data, ref p);
                if (skType != "StructProperty" || p + 8 > sliceEnd) break;
                ulong sz = BitConverter.ToUInt64(data, p); p += 8;
                _ = ReadFString(data, ref p); // PilotSkill
                p += 17;
                int subEnd = Math.Min(sliceEnd, p + (int)sz);
                var skDto = ReadPilotSkillSubStruct(data, p, subEnd);
                AssignPilotSkill(pilot, skName, skDto);
                p = subEnd;
            }

            ParsePilotTraitsAndQuirksInSlice(data, p, sliceEnd, pilot);
            pilots.Add(pilot);
        }
        return pilots;
    }

    private static string ExtractPilotNameBefore(byte[] data, int winStart, int winEnd, int idx)
    {
        // Check literal Callsign TextProperty first for custom and hired pilots
        int csPos = LastIndexOfAscii(data, "Callsign\0", winStart, winEnd);
        string? personaKeyName = null;
        if (csPos >= winStart)
        {
            int scanEnd = Math.Min(winEnd, csPos + 240);
            int tp = IndexOfAscii(data, "TextProperty\0", csPos);
            if (tp >= csPos && tp < scanEnd)
            {
                int q = tp + "TextProperty\0".Length;
                if (q + 9 < scanEnd)
                {
                    ulong sz = BitConverter.ToUInt64(data, q); q += 8 + 1;
                    int tEnd = Math.Min(scanEnd, q + (int)sz);
                    string? best = null;
                    for (int cur = q; cur < tEnd - 5; cur++)
                    {
                        int flen = BitConverter.ToInt32(data, cur);
                        if (flen >= 3 && flen <= 64 && cur + 4 + flen <= tEnd && data[cur + 4 + flen - 1] == 0)
                        {
                            bool ok = true;
                            for (int j = 0; j < flen - 1; j++)
                            {
                                byte b = data[cur + 4 + j];
                                if (b < 32 || b > 126) { ok = false; break; }
                            }
                            if (ok)
                            {
                                string s = Encoding.ASCII.GetString(data, cur + 4, flen - 1).Trim();
                                if (s.StartsWith("Persona_Character_", StringComparison.OrdinalIgnoreCase))
                                {
                                    // Issue/bug is: story pilot callsigns come through as Persona_Character_<Name>_Callsign.
                                    // Solution is: strip the prefix/suffix and format the actual pilot name.
                                    string body = s["Persona_Character_".Length..];
                                    int under = body.IndexOf('_');
                                    if (under > 0) body = body[..under];
                                    if (!string.IsNullOrWhiteSpace(body)) personaKeyName = FormatFactionDisplayName(body);
                                }
                                else if (!string.IsNullOrWhiteSpace(s) && !s.StartsWith("Persona_", StringComparison.OrdinalIgnoreCase) && !s.Contains("_Callsign", StringComparison.OrdinalIgnoreCase) && !s.Contains("DialogueVoice", StringComparison.OrdinalIgnoreCase))
                                {
                                    best = s;
                                }
                            }
                        }
                    }
                    if (!string.IsNullOrWhiteSpace(best)) return best;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(personaKeyName)) return personaKeyName;

        // Issue/bug is: falling back to DialogueVoiceAssetId labeled story pilots as Male_Ally_4.
        // Solution is: read PortraitAssetId -> PrimaryAssetName instead.
        int portPos = LastIndexOfAscii(data, "PortraitAssetId\0", winStart, winEnd);
        if (portPos >= winStart)
        {
            int portEnd = Math.Min(winEnd, portPos + 360);
            int pan = IndexOfAscii(data, "PrimaryAssetName\0", portPos);
            if (pan >= portPos && pan < portEnd)
            {
                int q = pan + "PrimaryAssetName\0".Length;
                if (ReadFString(data, ref q) == "NameProperty" && q + 9 < portEnd)
                {
                    q += 9;
                    string assetName = ReadFString(data, ref q);
                    if (!string.IsNullOrWhiteSpace(assetName) && !assetName.Equals("None", StringComparison.OrdinalIgnoreCase))
                    {
                        return FormatFactionDisplayName(assetName);
                    }
                }
            }
        }

        // Fallback to literal FullName TextProperty if present
        int fnPos = LastIndexOfAscii(data, "FullName\0", winStart, winEnd);
        if (fnPos >= winStart)
        {
            int scanEnd = Math.Min(winEnd, fnPos + 220);
            int tp = IndexOfAscii(data, "TextProperty\0", fnPos);
            if (tp >= fnPos && tp < scanEnd)
            {
                int q = tp + "TextProperty\0".Length;
                if (q + 9 < scanEnd)
                {
                    ulong sz = BitConverter.ToUInt64(data, q); q += 8 + 1;
                    int tEnd = Math.Min(scanEnd, q + (int)sz);
                    for (int cur = q; cur < tEnd - 5; cur++)
                    {
                        int flen = BitConverter.ToInt32(data, cur);
                        if (flen >= 3 && flen <= 48 && cur + 4 + flen <= tEnd && data[cur + 4 + flen - 1] == 0)
                        {
                            bool ok = true;
                            for (int j = 0; j < flen - 1; j++) { byte b = data[cur + 4 + j]; if (b < 32 || b > 126) { ok = false; break; } }
                            if (ok)
                            {
                                string s = Encoding.ASCII.GetString(data, cur + 4, flen - 1).Trim();
                                if (!string.IsNullOrWhiteSpace(s) && !s.StartsWith("Persona_", StringComparison.OrdinalIgnoreCase) && !Regex.IsMatch(s, "^[0-9A-Fa-f]{16,}$"))
                                    return s;
                            }
                        }
                    }
                }
            }
        }

        return $"Pilot #{idx + 1}";
    }

    private static int LastIndexOfAscii(byte[] data, string ascii, int start, int end)
    {
        int last = -1;
        int cur = start;
        while (cur < end)
        {
            int found = IndexOfAscii(data, ascii, cur);
            if (found < 0 || found >= end) break;
            last = found;
            cur = found + 1;
        }
        return last;
    }

    private static SavePilotSkillDto ReadPilotSkillSubStruct(byte[] data, int start, int end)
    {
        var dto = new SavePilotSkillDto();
        int sc = IndexOfAscii(data, "SkillCap\0", start);
        if (sc >= start && sc < end)
        {
            int q = sc + "SkillCap\0".Length;
            string qt = ReadFString(data, ref q);
            if (qt == "ByteProperty" && q + 8 < end)
            {
                q += 8;
                _ = ReadFString(data, ref q); // "None"
                q += 1;
                if (q < end) dto.Cap = data[q];
            }
        }
        int te = IndexOfAscii(data, "TotalExp\0", start);
        if (te >= start && te < end)
        {
            int q = te + "TotalExp\0".Length;
            string qt = ReadFString(data, ref q);
            if (qt == "IntProperty" && q + 13 <= end)
            {
                q += 9;
                dto.TotalExp = BitConverter.ToInt32(data, q);
            }
        }
        return dto;
    }

    private static void AssignPilotSkill(SavePilotDto p, string name, SavePilotSkillDto sk)
    {
        if (name.Equals("Ballistics", StringComparison.OrdinalIgnoreCase)) p.Ballistics = sk;
        else if (name.Equals("Energy", StringComparison.OrdinalIgnoreCase)) p.Energy = sk;
        else if (name.Equals("Missile", StringComparison.OrdinalIgnoreCase)) p.Missile = sk;
        else if (name.Equals("Evasiveness", StringComparison.OrdinalIgnoreCase)) p.Evasiveness = sk;
        else if (name.Equals("Shielding", StringComparison.OrdinalIgnoreCase)) p.Shielding = sk;
        else if (name.Equals("HeatManagement", StringComparison.OrdinalIgnoreCase)) p.HeatManagement = sk;
    }

    private static SavePilotSkillDto? GetPilotSkill(SavePilotDto p, string name)
    {
        if (name.Equals("Ballistics", StringComparison.OrdinalIgnoreCase)) return p.Ballistics;
        if (name.Equals("Energy", StringComparison.OrdinalIgnoreCase)) return p.Energy;
        if (name.Equals("Missile", StringComparison.OrdinalIgnoreCase)) return p.Missile;
        if (name.Equals("Evasiveness", StringComparison.OrdinalIgnoreCase)) return p.Evasiveness;
        if (name.Equals("Shielding", StringComparison.OrdinalIgnoreCase)) return p.Shielding;
        if (name.Equals("HeatManagement", StringComparison.OrdinalIgnoreCase)) return p.HeatManagement;
        return null;
    }

    private static void PatchPilotsInPlace(byte[] output, List<SavePilotDto>? desiredPilots)
    {
        if (desiredPilots == null || desiredPilots.Count == 0) return;
        var byIndex = desiredPilots.ToDictionary(p => p.Index);

        var (rmStart, rmEnd, maxCount) = GetPilotRosterBounds(output);
        if (rmStart < 0 || rmEnd <= rmStart || maxCount <= 0) return;

        int searchPos = rmStart;
        int idx = 0;
        while (searchPos < rmEnd && idx < maxCount)
        {
            int ssPos = IndexOfAscii(output, "PilotSkillSet\0", searchPos);
            if (ssPos < 0 || ssPos >= rmEnd) break;
            int p = ssPos + "PilotSkillSet\0".Length + 17;

            byIndex.TryGetValue(idx, out var desired);
            for (int k = 0; k < 10 && p < rmEnd - 4; k++)
            {
                string skName = ReadFString(output, ref p);
                if (string.IsNullOrEmpty(skName) || skName == "None") break;
                string skType = ReadFString(output, ref p);
                if (skType != "StructProperty" || p + 8 > rmEnd) break;
                ulong sz = BitConverter.ToUInt64(output, p); p += 8;
                _ = ReadFString(output, ref p);
                p += 17;
                int subEnd = Math.Min(rmEnd, p + (int)sz);

                var targetSk = desired != null ? GetPilotSkill(desired, skName) : null;
                if (targetSk != null)
                {
                    int sc = IndexOfAscii(output, "SkillCap\0", p);
                    if (sc >= p && sc < subEnd)
                    {
                        int q = sc + "SkillCap\0".Length;
                        if (ReadFString(output, ref q) == "ByteProperty" && q + 8 < subEnd)
                        {
                            q += 8;
                            _ = ReadFString(output, ref q);
                            q += 1;
                            // Issue/bug is: an unrelated edit could reduce an existing modded cap.
                            // Solution is: preserve stored values exactly and bound only deliberate changes.
                            if (q < subEnd && output[q] != targetSk.Cap)
                            {
                                Require(targetSk.Cap is >= 1 and <= 20, "New skill cap outside editor range.");
                                output[q] = (byte)targetSk.Cap;
                            }
                        }
                    }
                    int te = IndexOfAscii(output, "TotalExp\0", p);
                    if (te >= p && te < subEnd)
                    {
                        int q = te + "TotalExp\0".Length;
                        if (ReadFString(output, ref q) == "IntProperty" && q + 13 <= subEnd)
                        {
                            q += 9;
                            BitConverter.GetBytes(Math.Max(0, targetSk.TotalExp)).CopyTo(output, q);
                        }
                    }
                }
                p = subEnd;
            }

            idx++;
            searchPos = p;
        }
    }

    private static bool IsSafePilotGvasToken(string s)
    {
        if (string.IsNullOrWhiteSpace(s) || s.Length > 160) return false;
        foreach (char c in s)
        {
            if (!(char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == '-')) return false;
        }
        return true;
    }

    private sealed class RosterContainerOffsets
    {
        public int PmdOuterSizeOffset;
        public ulong PmdOuterSize;
        public int PmdInnerCountOffset;
        public uint PmdInnerCount;
        public int RmSizeOffset;
        public ulong RmSize;
        public int PrOuterSizeOffset;
        public ulong PrOuterSize;
        public int PrInnerSizeOffset;
        public ulong PrInnerSize;
        public int PrStart;
        public int PrEnd;
        public int PrCount;
    }

    private static RosterContainerOffsets? ResolveRosterContainerOffsets(byte[] buf)
    {
        int pmdName = IndexOfAscii(buf, "PersistentModelData\0", 0);
        if (pmdName < 0) return null;
        int pmdArr = IndexOfAscii(buf, "ArrayProperty\0", pmdName);
        if (pmdArr < 0) return null;
        int pmdOuterSizeOffset = pmdArr + "ArrayProperty\0".Length;
        if (pmdOuterSizeOffset + 8 > buf.Length) return null;
        ulong pmdOuter = BitConverter.ToUInt64(buf, pmdOuterSizeOffset);
        int p = pmdOuterSizeOffset + 8;
        if (ReadFString(buf, ref p) != "ByteProperty") return null;
        p += 1;
        int pmdInnerCountOffset = p;
        if (pmdInnerCountOffset + 4 > buf.Length) return null;
        uint pmdInner = BitConverter.ToUInt32(buf, pmdInnerCountOffset);
        if (pmdOuter != (ulong)pmdInner + 4UL) return null;

        int rmName = IndexOfAscii(buf, "RosterModel\0", pmdInnerCountOffset);
        if (rmName < 0) return null;
        int rmOp = rmName + "RosterModel\0".Length;
        if (ReadFString(buf, ref rmOp) != "ObjectProperty" || rmOp + 9 > buf.Length) return null;
        int rmSizeOffset = rmOp;
        ulong rmSize = BitConverter.ToUInt64(buf, rmSizeOffset);
        int rmObjStart = rmSizeOffset + 8 + 1;
        int clsPos = rmObjStart;
        string rmCls = ReadFString(buf, ref clsPos);
        if (!rmCls.Contains("MWRosterModel", StringComparison.OrdinalIgnoreCase)) return null;
        long rmObjEnd = rmObjStart + (long)rmSize;
        if (rmObjEnd > buf.Length) return null;

        int prName = IndexOfAscii(buf, "PilotRoster\0", clsPos);
        if (prName < 0 || prName >= rmObjEnd) return null;
        int q = prName + "PilotRoster\0".Length;
        if (ReadFString(buf, ref q) != "ArrayProperty" || q + 8 > rmObjEnd) return null;
        int prOuterSizeOffset = q;
        ulong prOuterSize = BitConverter.ToUInt64(buf, prOuterSizeOffset); q += 8;
        if (ReadFString(buf, ref q) != "StructProperty") return null;
        q += 1;
        if (q + 4 > rmObjEnd) return null;
        int prCount = (int)BitConverter.ToUInt32(buf, q); q += 4;
        _ = ReadFString(buf, ref q); // PilotRoster
        if (ReadFString(buf, ref q) != "StructProperty" || q + 8 > rmObjEnd) return null;
        int prInnerSizeOffset = q;
        ulong prInnerSize = BitConverter.ToUInt64(buf, prInnerSizeOffset); q += 8;
        string structType = ReadFString(buf, ref q);
        if (structType != "PilotPersona") return null;
        q += 17;
        long prEndLong = q + (long)prInnerSize;
        if (prEndLong > rmObjEnd || prEndLong > buf.Length || prCount < 0 || prCount > 128) return null;

        return new RosterContainerOffsets
        {
            PmdOuterSizeOffset = pmdOuterSizeOffset,
            PmdOuterSize = pmdOuter,
            PmdInnerCountOffset = pmdInnerCountOffset,
            PmdInnerCount = pmdInner,
            RmSizeOffset = rmSizeOffset,
            RmSize = rmSize,
            PrOuterSizeOffset = prOuterSizeOffset,
            PrOuterSize = prOuterSize,
            PrInnerSizeOffset = prInnerSizeOffset,
            PrInnerSize = prInnerSize,
            PrStart = q,
            PrEnd = (int)prEndLong,
            PrCount = prCount
        };
    }

    private static byte[] PatchPilotTraitsAndQuirks(byte[] orig, List<SavePilotDto>? desiredPilots)
    {
        // Issue/bug is: variable-length edits to PilotTraits or Attributes (GameplayTagContainer) inside PilotRoster would corrupt GVAS length fields if spliced naively.
        // Solution is: re-resolve exact PersistentModelData, RosterModel, and PilotRoster container offsets per modified pilot, verify exact tag-stream boundaries, preserve all non-quirk system tags verbatim, and update every enclosing length field atomically.
        if (desiredPilots == null || desiredPilots.Count == 0) return orig;
        var modified = desiredPilots.Where(p => p.TraitsModified || p.QuirksModified || p.PortraitModified).ToList();
        if (modified.Count == 0) return orig;

        byte[] cur = orig;

        foreach (var desired in modified)
        {
            // 0. Patch PortraitAssetId (StructProperty PortraitAssetId -> MWPortraitAsset PrimaryAssetName)
            // Issue/bug is: PortraitAssetId is nested inside PersonaData (StructProperty Persona), so changing portrait string length without updating PersonaData's UInt64 size header caused UE4 to lose binary stream sync and drop all pilots, mechs, and objectives after that pilot.
            // Solution is: locate and verify the enclosing PersonaData StructProperty header before splicing PortraitAssetId, and update PersonaData's UInt64 size header atomically alongside PersistentModelData, RosterModel, PilotRoster, and PortraitAssetId.
            if (desired.PortraitModified)
            {
                string targetPortrait = (desired.PortraitId ?? "").Trim();
                if (IsSafePilotGvasToken(targetPortrait) && !targetPortrait.Equals("None", StringComparison.OrdinalIgnoreCase))
                {
                    var c = ResolveRosterContainerOffsets(cur);
                    if (c != null)
                    {
                        var ssPositions = GetPilotSkillSetPositions(cur, c.PrStart, c.PrEnd, c.PrCount);
                        if (desired.Index >= 0 && desired.Index < ssPositions.Count)
                        {
                            int ssPos = ssPositions[desired.Index];
                            int prevBoundary = desired.Index == 0 ? c.PrStart : ssPositions[desired.Index - 1];
                            int pos = IndexOfAscii(cur, "PortraitAssetId\0", prevBoundary);
                            if (pos >= prevBoundary && pos < ssPos)
                            {
                                int personaPos = LastIndexOfAscii(cur, "PersonaData\0", prevBoundary, pos);
                                int personaSizeOffset = -1;
                                ulong oldPersonaSz = 0;
                                long personaPayloadEndLong = -1;
                                if (personaPos >= prevBoundary && personaPos < pos)
                                {
                                    int pd = personaPos + "PersonaData\0".Length;
                                    if (ReadFString(cur, ref pd) == "StructProperty" && pd + 8 <= pos)
                                    {
                                        personaSizeOffset = pd;
                                        oldPersonaSz = BitConverter.ToUInt64(cur, personaSizeOffset); pd += 8;
                                        string pStype = ReadFString(cur, ref pd);
                                        pd += 17;
                                        if (pStype == "Persona" && pd <= pos)
                                        {
                                            personaPayloadEndLong = pd + (long)oldPersonaSz;
                                        }
                                        else
                                        {
                                            personaSizeOffset = -1;
                                        }
                                    }
                                }

                                int tp = pos + "PortraitAssetId\0".Length;
                                if (personaSizeOffset >= 0 && ReadFString(cur, ref tp) == "StructProperty" && tp + 8 <= ssPos)
                                {
                                    int portraitSizeOffset = tp;
                                    ulong oldPortraitSz = BitConverter.ToUInt64(cur, portraitSizeOffset); tp += 8;
                                    string stype = ReadFString(cur, ref tp);
                                    tp += 17;
                                    int payloadStart = tp;
                                    long payloadEndLong = payloadStart + (long)oldPortraitSz;
                                    if (stype == "PortraitAssetId" && oldPortraitSz >= 32 && payloadEndLong <= personaPayloadEndLong && personaPayloadEndLong <= ssPos)
                                    {
                                        int payloadEnd = (int)payloadEndLong;
                                        string existingPortrait = ExtractPortraitIdBefore(cur, prevBoundary, ssPos);
                                        if (!existingPortrait.Equals(targetPortrait, StringComparison.Ordinal))
                                        {
                                            byte[] pat = PropStruct("PrimaryAssetType", "PrimaryAssetType", Concat(PropName("Name", "MWPortraitAsset"), FStr("None")));
                                            byte[] pan = PropName("PrimaryAssetName", targetPortrait);
                                            byte[] paid = PropStruct("ID", "PrimaryAssetId", Concat(pat, pan, FStr("None")));
                                            byte[] newPayload = Concat(paid, FStr("None"));
                                            long delta = newPayload.LongLength - (long)oldPortraitSz;

                                            byte[] next = new byte[cur.LongLength + delta];
                                            Buffer.BlockCopy(cur, 0, next, 0, payloadStart);
                                            Buffer.BlockCopy(newPayload, 0, next, payloadStart, newPayload.Length);
                                            Buffer.BlockCopy(cur, payloadEnd, next, payloadStart + newPayload.Length, cur.Length - payloadEnd);

                                            WriteUInt64(next, c.PmdOuterSizeOffset, checked((ulong)((long)c.PmdOuterSize + delta)));
                                            WriteUInt32(next, c.PmdInnerCountOffset, checked((uint)((long)c.PmdInnerCount + delta)));
                                            WriteUInt64(next, c.RmSizeOffset, checked((ulong)((long)c.RmSize + delta)));
                                            WriteUInt64(next, c.PrOuterSizeOffset, checked((ulong)((long)c.PrOuterSize + delta)));
                                            WriteUInt64(next, c.PrInnerSizeOffset, checked((ulong)((long)c.PrInnerSize + delta)));
                                            WriteUInt64(next, personaSizeOffset, checked((ulong)((long)oldPersonaSz + delta)));
                                            WriteUInt64(next, portraitSizeOffset, checked((ulong)newPayload.LongLength));
                                            cur = next;
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

            // 1. Patch PilotTraits (ArrayProperty of StructProperty PilotTraitDataAssetId)
            if (desired.TraitsModified)
            {
                var c = ResolveRosterContainerOffsets(cur);
                if (c != null)
                {
                    var ssPositions = GetPilotSkillSetPositions(cur, c.PrStart, c.PrEnd, c.PrCount);
                    if (desired.Index >= 0 && desired.Index < ssPositions.Count)
                    {
                        int sliceStart = ssPositions[desired.Index];
                        int sliceEnd = (desired.Index + 1 < ssPositions.Count) ? ssPositions[desired.Index + 1] : c.PrEnd;
                        int ptPos = IndexOfAscii(cur, "PilotTraits\0", sliceStart);
                        if (ptPos >= sliceStart && ptPos < sliceEnd)
                        {
                            int tp = ptPos + "PilotTraits\0".Length;
                            if (ReadFString(cur, ref tp) == "ArrayProperty" && tp + 8 <= sliceEnd)
                            {
                                int ptOuterSizeOffset = tp;
                                ulong oldPtOuter = BitConverter.ToUInt64(cur, ptOuterSizeOffset); tp += 8;
                                string elemType = ReadFString(cur, ref tp);
                                tp += 1;
                                if (elemType == "StructProperty" && tp + 4 <= sliceEnd && oldPtOuter <= (ulong)(sliceEnd - tp))
                                {
                                    int ptCountOffset = tp;
                                    tp += 4;
                                    _ = ReadFString(cur, ref tp); // PilotTraits
                                    string innerType = ReadFString(cur, ref tp);
                                    if (innerType == "StructProperty" && tp + 8 <= sliceEnd)
                                    {
                                        int ptInnerSizeOffset = tp;
                                        ulong oldPtInner = BitConverter.ToUInt64(cur, ptInnerSizeOffset); tp += 8;
                                        string structType = ReadFString(cur, ref tp);
                                        tp += 17;
                                        int elemStart = tp;
                                        long elemEndLong = elemStart + (long)oldPtInner;
                                        if (structType == "PilotTraitDataAssetId" && elemEndLong <= sliceEnd)
                                        {
                                            int elemEnd = (int)elemEndLong;
                                            var existingPilot = new SavePilotDto();
                                            ParsePilotTraitsAndQuirksInSlice(cur, sliceStart, sliceEnd, existingPilot);

                                            var finalTraits = new List<string>();
                                            foreach (string rawT in desired.Traits ?? new List<string>())
                                            {
                                                string t = (rawT ?? "").Trim();
                                                if (IsSafePilotGvasToken(t) && !t.Equals("None", StringComparison.OrdinalIgnoreCase) && !finalTraits.Contains(t, StringComparer.OrdinalIgnoreCase))
                                                {
                                                    finalTraits.Add(t);
                                                }
                                            }

                                            if (!existingPilot.Traits.SequenceEqual(finalTraits, StringComparer.Ordinal))
                                            {
                                                using var elems = new MemoryStream();
                                                foreach (string tid in finalTraits)
                                                {
                                                    byte[] pat = PropStruct("PrimaryAssetType", "PrimaryAssetType", Concat(PropName("Name", "MWPilotTraitDataAsset"), FStr("None")));
                                                    byte[] pan = PropName("PrimaryAssetName", tid);
                                                    byte[] paid = PropStruct("ID", "PrimaryAssetId", Concat(pat, pan, FStr("None")));
                                                    WriteBytes(elems, Concat(paid, FStr("None")));
                                                }
                                                byte[] newElemBytes = elems.ToArray();
                                                long delta = newElemBytes.LongLength - (long)oldPtInner;

                                                byte[] next = new byte[cur.LongLength + delta];
                                                Buffer.BlockCopy(cur, 0, next, 0, elemStart);
                                                if (newElemBytes.Length > 0)
                                                    Buffer.BlockCopy(newElemBytes, 0, next, elemStart, newElemBytes.Length);
                                                Buffer.BlockCopy(cur, elemEnd, next, elemStart + newElemBytes.Length, cur.Length - elemEnd);

                                                WriteUInt64(next, c.PmdOuterSizeOffset, checked((ulong)((long)c.PmdOuterSize + delta)));
                                                WriteUInt32(next, c.PmdInnerCountOffset, checked((uint)((long)c.PmdInnerCount + delta)));
                                                WriteUInt64(next, c.RmSizeOffset, checked((ulong)((long)c.RmSize + delta)));
                                                WriteUInt64(next, c.PrOuterSizeOffset, checked((ulong)((long)c.PrOuterSize + delta)));
                                                WriteUInt64(next, c.PrInnerSizeOffset, checked((ulong)((long)c.PrInnerSize + delta)));
                                                WriteUInt64(next, ptOuterSizeOffset, checked((ulong)((long)oldPtOuter + delta)));
                                                WriteUInt32(next, ptCountOffset, checked((uint)finalTraits.Count));
                                                WriteUInt64(next, ptInnerSizeOffset, checked((ulong)newElemBytes.LongLength));
                                                cur = next;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

            // 2. Patch Attributes (StructProperty GameplayTagContainer) - preserve ALL non-PilotQuirk.Quirks.* tags verbatim
            if (desired.QuirksModified)
            {
                var c = ResolveRosterContainerOffsets(cur);
                if (c != null)
                {
                    var ssPositions = GetPilotSkillSetPositions(cur, c.PrStart, c.PrEnd, c.PrCount);
                    if (desired.Index >= 0 && desired.Index < ssPositions.Count)
                    {
                        int sliceStart = ssPositions[desired.Index];
                        int sliceEnd = (desired.Index + 1 < ssPositions.Count) ? ssPositions[desired.Index + 1] : c.PrEnd;
                        int attrPos = IndexOfAscii(cur, "Attributes\0", sliceStart);
                        if (attrPos >= sliceStart && attrPos < sliceEnd)
                        {
                            int tp = attrPos + "Attributes\0".Length;
                            if (ReadFString(cur, ref tp) == "StructProperty" && tp + 8 <= sliceEnd)
                            {
                                int attrSizeOffset = tp;
                                ulong oldAttrSize = BitConverter.ToUInt64(cur, attrSizeOffset); tp += 8;
                                string structType = ReadFString(cur, ref tp);
                                tp += 17;
                                int attrPayloadStart = tp;
                                long attrPayloadEndLong = attrPayloadStart + (long)oldAttrSize;
                                if (structType == "GameplayTagContainer" && oldAttrSize >= 4 && attrPayloadEndLong <= sliceEnd)
                                {
                                    int attrPayloadEnd = (int)attrPayloadEndLong;
                                    int r = attrPayloadStart;
                                    uint existingCount = BitConverter.ToUInt32(cur, r); r += 4;
                                    if (existingCount <= 512)
                                    {
                                        var preservedTags = new List<string>();
                                        var existingQuirks = new List<string>();
                                        bool parsedClean = true;
                                        for (uint i = 0; i < existingCount; i++)
                                        {
                                            if (r >= attrPayloadEnd) { parsedClean = false; break; }
                                            string tag = ReadFString(cur, ref r);
                                            if (string.IsNullOrEmpty(tag)) { parsedClean = false; break; }
                                            if (tag.StartsWith("PilotQuirk.Quirks.", StringComparison.OrdinalIgnoreCase))
                                                existingQuirks.Add(tag);
                                            else
                                                preservedTags.Add(tag);
                                        }

                                        if (parsedClean && r == attrPayloadEnd)
                                        {
                                            var desiredQuirks = new List<string>();
                                            foreach (string rawQ in desired.Quirks ?? new List<string>())
                                            {
                                                string qTag = (rawQ ?? "").Trim();
                                                if (qTag.StartsWith("PilotQuirk.Quirks.", StringComparison.OrdinalIgnoreCase)
                                                    && IsSafePilotGvasToken(qTag)
                                                    && !desiredQuirks.Contains(qTag, StringComparer.OrdinalIgnoreCase))
                                                {
                                                    desiredQuirks.Add(qTag);
                                                }
                                            }

                                            bool capChanged = false;
                                            if (desired.PositiveQuirkCap.HasValue)
                                            {
                                                int reqCap = Math.Clamp(desired.PositiveQuirkCap.Value, 0, 14);
                                                string capTag = $"PilotQuirk.Logic.QuirkCap.{reqCap}Positive";
                                                int existingCapIdx = preservedTags.FindIndex(t => t.StartsWith("PilotQuirk.Logic.QuirkCap.", StringComparison.OrdinalIgnoreCase) && t.EndsWith("Positive", StringComparison.OrdinalIgnoreCase));
                                                if (existingCapIdx >= 0)
                                                {
                                                    if (!preservedTags[existingCapIdx].Equals(capTag, StringComparison.Ordinal))
                                                    {
                                                        preservedTags[existingCapIdx] = capTag;
                                                        capChanged = true;
                                                    }
                                                }
                                                else
                                                {
                                                    preservedTags.Add(capTag);
                                                    capChanged = true;
                                                }
                                            }

                                            if (capChanged || !existingQuirks.SequenceEqual(desiredQuirks, StringComparer.Ordinal))
                                            {
                                                var finalTags = new List<string>(preservedTags.Count + desiredQuirks.Count);
                                                finalTags.AddRange(preservedTags);
                                                finalTags.AddRange(desiredQuirks);

                                                using var payloadMs = new MemoryStream();
                                                WriteBytes(payloadMs, BitConverter.GetBytes(checked((uint)finalTags.Count)));
                                                foreach (string tag in finalTags)
                                                {
                                                    WriteBytes(payloadMs, FStr(tag));
                                                }
                                                byte[] newAttrPayload = payloadMs.ToArray();
                                                long delta = newAttrPayload.LongLength - (long)oldAttrSize;

                                                byte[] next = new byte[cur.LongLength + delta];
                                                Buffer.BlockCopy(cur, 0, next, 0, attrPayloadStart);
                                                Buffer.BlockCopy(newAttrPayload, 0, next, attrPayloadStart, newAttrPayload.Length);
                                                Buffer.BlockCopy(cur, attrPayloadEnd, next, attrPayloadStart + newAttrPayload.Length, cur.Length - attrPayloadEnd);

                                                WriteUInt64(next, c.PmdOuterSizeOffset, checked((ulong)((long)c.PmdOuterSize + delta)));
                                                WriteUInt32(next, c.PmdInnerCountOffset, checked((uint)((long)c.PmdInnerCount + delta)));
                                                WriteUInt64(next, c.RmSizeOffset, checked((ulong)((long)c.RmSize + delta)));
                                                WriteUInt64(next, c.PrOuterSizeOffset, checked((ulong)((long)c.PrOuterSize + delta)));
                                                WriteUInt64(next, c.PrInnerSizeOffset, checked((ulong)((long)c.PrInnerSize + delta)));
                                                WriteUInt64(next, attrSizeOffset, checked((ulong)newAttrPayload.LongLength));
                                                cur = next;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        return cur;
    }

    private static (bool CantinasLocked, List<string> UnlockedTraits) ParseCantinaState(byte[] data)
    {
        // Issue/bug is: Unreal Engine 4 GVAS omits default false booleans, so unlocked saves without bAreCantinasLocked were falsely marked locked even when traits were already active.
        // Solution is: treat Cantinas as locked only when bAreCantinasLocked is explicitly present and true (and unlock whenever UnlockedMechTraitsList already has entries).
        bool locked = false;
        int clPos = IndexOfAscii(data, "bAreCantinasLocked\0", 0);
        if (clPos >= 0)
        {
            int p = clPos + "bAreCantinasLocked\0".Length;
            string pt = ReadFString(data, ref p);
            if (pt == "BoolProperty" && p + 9 < data.Length)
            {
                p += 8; // uint64 size=0
                locked = data[p] != 0;
            }
        }

        var traits = new List<string>();
        int mtStart = IndexOfAscii(data, "/Script/MechWarrior.MWMechTraitModel\0", 0);
        if (mtStart >= 0)
        {
            int mtEnd = IndexOfAscii(data, "/Script/MechWarrior.MWAchievementModel\0", mtStart);
            if (mtEnd < mtStart) mtEnd = Math.Min(data.Length, mtStart + 65536);
            int cur = mtStart;
            while (cur < mtEnd)
            {
                int pan = IndexOfAscii(data, "PrimaryAssetName\0", cur);
                if (pan < 0 || pan >= mtEnd) break;
                int q = pan + "PrimaryAssetName\0".Length;
                if (ReadFString(data, ref q) == "NameProperty" && q + 9 < mtEnd)
                {
                    q += 9;
                    string tName = ReadFString(data, ref q);
                    if (!string.IsNullOrWhiteSpace(tName) && !traits.Contains(tName, StringComparer.OrdinalIgnoreCase))
                    {
                        traits.Add(tName);
                    }
                }
                cur = q;
            }
        }

        return (locked, traits);
    }

    private static bool IsValidGvasAsciiIdentifier(byte[] buf, int offset)
    {
        if (offset < 0 || offset + 5 > buf.Length) return false;
        int len = BitConverter.ToInt32(buf, offset);
        if (len < 2 || len > 256) return false;
        int end = offset + 4 + len;
        if (end > buf.Length || buf[end - 1] != 0) return false;
        for (int i = offset + 4; i < end - 1; i++)
        {
            byte b = buf[i];
            if (b < 0x20 || b > 0x7E) return false;
        }
        return true;
    }

    private static bool WalkGvasPropertyListExact(byte[] buf, int start, int expectedEnd, string contextLabel, bool validateNestedPersonaAndTags, out string error)
    {
        error = "";
        int pos = start;
        int guard = 0;
        while (pos < expectedEnd)
        {
            if (++guard > 2048)
            {
                error = $"{contextLabel}: exceeded property walk limit at offset {pos}.";
                return false;
            }
            if (!IsValidGvasAsciiIdentifier(buf, pos))
            {
                error = $"{contextLabel}: invalid GVAS property name at offset {pos} (expected boundary {expectedEnd}).";
                return false;
            }
            string propName = ReadFString(buf, ref pos);
            if (propName == "None")
            {
                if (pos != expectedEnd)
                {
                    error = $"{contextLabel}: None terminator ended at {pos}, expected {expectedEnd} (delta {pos - expectedEnd} bytes).";
                    return false;
                }
                return true;
            }
            if (!IsValidGvasAsciiIdentifier(buf, pos))
            {
                error = $"{contextLabel}.{propName}: invalid property type FString at offset {pos}.";
                return false;
            }
            string propType = ReadFString(buf, ref pos);
            if (pos + 8 > expectedEnd)
            {
                error = $"{contextLabel}.{propName}: truncated size header at offset {pos}.";
                return false;
            }
            ulong propSize = BitConverter.ToUInt64(buf, pos); pos += 8;
            string structType = "";
            string elemType = "";

            if (propType == "StructProperty")
            {
                if (!IsValidGvasAsciiIdentifier(buf, pos))
                {
                    error = $"{contextLabel}.{propName}: invalid StructProperty type at offset {pos}.";
                    return false;
                }
                structType = ReadFString(buf, ref pos);
                pos += 17; // 16-byte GUID + 1-byte null
            }
            else if (propType == "ArrayProperty" || propType == "SetProperty" || propType == "EnumProperty" || propType == "ByteProperty")
            {
                if (!IsValidGvasAsciiIdentifier(buf, pos))
                {
                    error = $"{contextLabel}.{propName}: invalid {propType} subtype at offset {pos}.";
                    return false;
                }
                elemType = ReadFString(buf, ref pos);
                pos += 1;
            }
            else if (propType == "MapProperty")
            {
                if (!IsValidGvasAsciiIdentifier(buf, pos))
                {
                    error = $"{contextLabel}.{propName}: invalid MapProperty key type at offset {pos}.";
                    return false;
                }
                _ = ReadFString(buf, ref pos);
                if (!IsValidGvasAsciiIdentifier(buf, pos))
                {
                    error = $"{contextLabel}.{propName}: invalid MapProperty value type at offset {pos}.";
                    return false;
                }
                _ = ReadFString(buf, ref pos);
                pos += 1;
            }
            else if (propType == "BoolProperty")
            {
                pos += 2; // 1-byte bool value + 1-byte null
            }
            else
            {
                pos += 1; // 1-byte null
            }

            long payloadEndLong = pos + (long)propSize;
            if (payloadEndLong > expectedEnd || payloadEndLong < pos)
            {
                error = $"{contextLabel}.{propName} ({propType}): declared size {propSize} overflows container end {expectedEnd} (would end at {payloadEndLong}).";
                return false;
            }
            int payloadStart = pos;
            int payloadEnd = (int)payloadEndLong;

            if (validateNestedPersonaAndTags && propType == "StructProperty" && propName == "PersonaData" && structType == "Persona")
            {
                if (!WalkGvasPropertyListExact(buf, payloadStart, payloadEnd, $"{contextLabel}.PersonaData", false, out error))
                    return false;
            }
            else if (validateNestedPersonaAndTags && propType == "StructProperty" && propName == "Attributes" && structType == "GameplayTagContainer")
            {
                if (propSize < 4)
                {
                    error = $"{contextLabel}.Attributes: GameplayTagContainer size {propSize} < 4.";
                    return false;
                }
                int r = payloadStart;
                uint tagCount = BitConverter.ToUInt32(buf, r); r += 4;
                if (tagCount > 1024)
                {
                    error = $"{contextLabel}.Attributes: unreasonable GameplayTag count {tagCount}.";
                    return false;
                }
                for (uint ti = 0; ti < tagCount; ti++)
                {
                    if (!IsValidGvasAsciiIdentifier(buf, r))
                    {
                        error = $"{contextLabel}.Attributes: invalid tag FString #{ti} at offset {r}.";
                        return false;
                    }
                    _ = ReadFString(buf, ref r);
                    if (r > payloadEnd)
                    {
                        error = $"{contextLabel}.Attributes: tag #{ti} overran declared end {payloadEnd}.";
                        return false;
                    }
                }
                if (r != payloadEnd)
                {
                    error = $"{contextLabel}.Attributes: GameplayTagContainer ended at {r}, expected {payloadEnd} (delta {r - payloadEnd} bytes).";
                    return false;
                }
            }
            else if (validateNestedPersonaAndTags && propType == "ArrayProperty" && propName == "PilotTraits" && elemType == "StructProperty")
            {
                int r = payloadStart;
                if (r + 4 > payloadEnd)
                {
                    error = $"{contextLabel}.PilotTraits: truncated array count.";
                    return false;
                }
                _ = BitConverter.ToUInt32(buf, r); r += 4;
                _ = ReadFString(buf, ref r); // PilotTraits
                if (ReadFString(buf, ref r) != "StructProperty" || r + 8 > payloadEnd)
                {
                    error = $"{contextLabel}.PilotTraits: malformed inner StructProperty header.";
                    return false;
                }
                ulong innerSz = BitConverter.ToUInt64(buf, r); r += 8;
                _ = ReadFString(buf, ref r); // PilotTraitDataAssetId
                r += 17;
                if (r + (long)innerSz != payloadEnd)
                {
                    error = $"{contextLabel}.PilotTraits: inner size {innerSz} ended at {r + (long)innerSz}, expected {payloadEnd}.";
                    return false;
                }
            }

            pos = payloadEnd;
        }

        error = $"{contextLabel}: reached boundary {expectedEnd} without encountering None terminator.";
        return false;
    }

    private static void VerifyGvasContainerBoundaries(byte[] data)
    {
        // Issue/bug is: subtle GVAS length mismatches in nested pilot structs can silently corrupt everything following PilotRoster on load.
        // Solution is: perform a strict 0-byte-tolerance boundary verification across PersistentModelData, RosterModel, PilotRoster, and every pilot's PersonaData, PilotTraits, and Attributes before writing to disk.
        var c = ResolveRosterContainerOffsets(data);
        if (c == null)
            throw new InvalidDataException("Pre-write GVAS safety check failed: could not resolve PersistentModelData / RosterModel / PilotRoster container headers.");

        long pmdStart = c.PmdInnerCountOffset + 4L;
        long pmdEnd = pmdStart + (long)c.PmdInnerCount;
        if (c.PmdOuterSize != (ulong)c.PmdInnerCount + 4UL || pmdEnd > data.Length)
            throw new InvalidDataException($"Pre-write GVAS safety check failed: PersistentModelData length mismatch (outer={c.PmdOuterSize}, inner={c.PmdInnerCount}, file={data.Length}).");
        if (pmdEnd < data.Length && !IsValidGvasAsciiIdentifier(data, (int)pmdEnd))
            throw new InvalidDataException($"Pre-write GVAS safety check failed: PersistentModelData end offset {pmdEnd} does not align to a valid GVAS property.");

        long rmObjStart = c.RmSizeOffset + 9L;
        long rmObjEnd = rmObjStart + (long)c.RmSize;
        if (rmObjEnd > pmdEnd || !IsValidGvasAsciiIdentifier(data, (int)rmObjEnd))
            throw new InvalidDataException($"Pre-write GVAS safety check failed: RosterModel end offset {rmObjEnd} does not align to the next model property.");

        int prOuterPayloadStart = c.PrOuterSizeOffset + 8;
        _ = ReadFString(data, ref prOuterPayloadStart); // StructProperty
        prOuterPayloadStart += 1;
        if (prOuterPayloadStart + (long)c.PrOuterSize != c.PrEnd)
            throw new InvalidDataException($"Pre-write GVAS safety check failed: PilotRoster outer size ({c.PrOuterSize}) disagrees with inner end ({c.PrEnd}).");

        int cur = c.PrStart;
        for (int pi = 0; pi < c.PrCount; pi++)
        {
            // Walk each PilotPersona element until its None terminator, validating PersonaData, PilotTraits, and Attributes inside
            int guard = 0;
            bool closed = false;
            bool seenPersona = false;
            while (cur < c.PrEnd)
            {
                if (++guard > 512)
                    throw new InvalidDataException($"Pre-write GVAS safety check failed: Pilot #{pi} exceeded property limit.");
                if (!IsValidGvasAsciiIdentifier(data, cur))
                    throw new InvalidDataException($"Pre-write GVAS safety check failed: Pilot #{pi} has invalid property name at offset {cur}.");
                string propName = ReadFString(data, ref cur);
                if (propName == "None")
                {
                    closed = true;
                    break;
                }
                if (!IsValidGvasAsciiIdentifier(data, cur))
                    throw new InvalidDataException($"Pre-write GVAS safety check failed: Pilot #{pi}.{propName} has invalid type at offset {cur}.");
                string propType = ReadFString(data, ref cur);
                if (cur + 8 > c.PrEnd)
                    throw new InvalidDataException($"Pre-write GVAS safety check failed: Pilot #{pi}.{propName} truncated size header.");
                ulong propSize = BitConverter.ToUInt64(data, cur); cur += 8;
                string structType = "";
                string elemType = "";
                if (propType == "StructProperty")
                {
                    structType = ReadFString(data, ref cur);
                    cur += 17;
                }
                else if (propType == "ArrayProperty" || propType == "SetProperty" || propType == "EnumProperty" || propType == "ByteProperty")
                {
                    elemType = ReadFString(data, ref cur);
                    cur += 1;
                }
                else if (propType == "MapProperty")
                {
                    _ = ReadFString(data, ref cur);
                    _ = ReadFString(data, ref cur);
                    cur += 1;
                }
                else if (propType == "BoolProperty")
                {
                    cur += 2;
                }
                else
                {
                    cur += 1;
                }

                long propEndLong = cur + (long)propSize;
                if (propEndLong > c.PrEnd || propEndLong < cur)
                    throw new InvalidDataException($"Pre-write GVAS safety check failed: Pilot #{pi}.{propName} overflows PilotRoster end {c.PrEnd}.");
                int propStart = cur;
                int propEnd = (int)propEndLong;

                if (propType == "StructProperty" && propName == "PersonaData" && structType == "Persona")
                {
                    Require(!seenPersona, "Duplicate PersonaData."); seenPersona = true;
                    if (!WalkGvasPropertyListExact(data, propStart, propEnd, $"Pilot#{pi}.PersonaData", false, out string err))
                        throw new InvalidDataException($"Pre-write GVAS safety check failed: {err}");
                }
                else if (propType == "StructProperty" && propName == "Attributes" && structType == "GameplayTagContainer")
                {
                    int r = propStart;
                    if (propSize < 4)
                        throw new InvalidDataException($"Pre-write GVAS safety check failed: Pilot #{pi}.Attributes size < 4.");
                    uint tagCount = BitConverter.ToUInt32(data, r); r += 4;
                    if (tagCount > 512)
                        throw new InvalidDataException($"Pre-write GVAS safety check failed: Pilot #{pi}.Attributes tag count {tagCount} out of range.");
                    for (uint ti = 0; ti < tagCount; ti++)
                    {
                        if (!IsValidGvasAsciiIdentifier(data, r))
                            throw new InvalidDataException($"Pre-write GVAS safety check failed: Pilot #{pi}.Attributes invalid tag #{ti} at {r}.");
                        _ = ReadFString(data, ref r);
                    }
                    if (r != propEnd)
                        throw new InvalidDataException($"Pre-write GVAS safety check failed: Pilot #{pi}.Attributes tag stream ended at {r}, expected {propEnd}.");
                }
                else if (propType == "ArrayProperty" && propName == "PilotTraits" && elemType == "StructProperty")
                {
                    int r = propStart;
                    if (r + 4 > propEnd)
                        throw new InvalidDataException($"Pre-write GVAS safety check failed: Pilot #{pi}.PilotTraits truncated count.");
                    uint traitCount = BitConverter.ToUInt32(data, r); r += 4;
                    _ = ReadFString(data, ref r);
                    if (ReadFString(data, ref r) != "StructProperty" || r + 8 > propEnd)
                        throw new InvalidDataException($"Pre-write GVAS safety check failed: Pilot #{pi}.PilotTraits malformed inner header.");
                    ulong innerSz = BitConverter.ToUInt64(data, r); r += 8;
                    Require(ReadFString(data, ref r) == "PilotTraitDataAssetId", "Unknown pilot trait schema.");
                    r += 17;
                    if (r + (long)innerSz != propEnd)
                        throw new InvalidDataException($"Pre-write GVAS safety check failed: Pilot #{pi}.PilotTraits inner size mismatch.");
                    // Issue/bug is: a correct byte length can conceal a false trait count.
                    // Solution is: walk each ID struct, including the empty-array case.
                    Require(traitCount <= 256, "Unsupported pilot trait count.");
                    for (uint k = 0; k < traitCount; k++)
                    {
                        int start = r;
                        Require(ReadFString(data,ref r) == "ID" && ReadFString(data,ref r) == "StructProperty",
                            "Malformed pilot trait.");
                        int size = checked((int)BitConverter.ToUInt64(data,r)); r += 8;
                        Require(ReadFString(data,ref r) == "PrimaryAssetId", "Unexpected trait ID.");
                        r += 17;
                        int stop = checked(r + size);
                        Require(stop <= propEnd && start < r, "Trait overflow.");
                        Require(WalkGvasPropertyListExact(data,r,stop,"Trait ID",false,out var reason),reason);
                        r = stop;
                        Require(ReadFString(data,ref r) == "None", "Missing trait terminator.");
                    }
                    Require(r == propEnd, "Pilot trait count mismatch.");
                }

                cur = propEnd;
            }
            Require(seenPersona, "Missing PersonaData.");
            if (!closed)
                throw new InvalidDataException($"Pre-write GVAS safety check failed: Pilot #{pi} missing None terminator before PilotRoster end {c.PrEnd}.");
        }

        if (cur != c.PrEnd)
            throw new InvalidDataException($"Pre-write GVAS safety check failed: PilotRoster ended at {cur}, expected {c.PrEnd} (delta {cur - c.PrEnd} bytes).");
        if (!IsValidGvasAsciiIdentifier(data, c.PrEnd))
            throw new InvalidDataException($"Pre-write GVAS safety check failed: PilotRoster end offset {c.PrEnd} does not align to a valid GVAS property.");
    }

    private static byte[] PatchUnlockedTraits(byte[] orig, List<string> desiredCantinaTraits)
    {
        int pmdName = IndexOfAscii(orig, "PersistentModelData\0", 0);
        if (pmdName < 0) return orig;
        int pmdArr = IndexOfAscii(orig, "ArrayProperty\0", pmdName);
        if (pmdArr < 0) return orig;
        int pmdOuterSizeOffset = pmdArr + "ArrayProperty\0".Length;
        ulong oldPmdOuter = BitConverter.ToUInt64(orig, pmdOuterSizeOffset);
        int p = pmdOuterSizeOffset + 8;
        _ = ReadFString(orig, ref p);
        p += 1;
        int pmdInnerCountOffset = p;
        uint oldPmdInner = BitConverter.ToUInt32(orig, pmdInnerCountOffset);

        int mtName = IndexOfAscii(orig, "MechTraitModel\0", pmdInnerCountOffset);
        if (mtName < 0) return orig;
        int mtOp = IndexOfAscii(orig, "ObjectProperty\0", mtName);
        if (mtOp < 0) return orig;
        int mtSizeOffset = mtOp + "ObjectProperty\0".Length;
        ulong oldMtSize = BitConverter.ToUInt64(orig, mtSizeOffset);

        int umt = IndexOfAscii(orig, "UnlockedMechTraitsList\0", mtSizeOffset);
        if (umt < 0) return orig;
        int tp = umt + "UnlockedMechTraitsList\0".Length;
        if (ReadFString(orig, ref tp) != "ArrayProperty") return orig;
        int arrSizeOffset = tp;
        ulong oldArrSize = BitConverter.ToUInt64(orig, arrSizeOffset);
        tp += 8;
        _ = ReadFString(orig, ref tp); // StructProperty
        tp += 1;
        int countOffset = tp;
        tp += 4;
        _ = ReadFString(orig, ref tp); // UnlockedMechTraitsList
        _ = ReadFString(orig, ref tp); // StructProperty
        int innerSizeOffset = tp;
        ulong oldInnerSize = BitConverter.ToUInt64(orig, innerSizeOffset);
        tp += 8;
        _ = ReadFString(orig, ref tp); // MechTraitDataAssetId
        tp += 17;

        int elemStart = tp;
        int elemEnd = elemStart + (int)oldInnerSize;

        // Keep existing MechroleTrait_* entries so default role traits stay intact
        var (_, existing) = ParseCantinaState(orig);
        var finalList = new List<string>();
        foreach (string ex in existing)
        {
            if (ex.StartsWith("MechroleTrait_", StringComparison.OrdinalIgnoreCase) && !finalList.Contains(ex, StringComparer.OrdinalIgnoreCase))
            {
                finalList.Add(ex);
            }
        }
        foreach (string dt in desiredCantinaTraits)
        {
            if (!string.IsNullOrWhiteSpace(dt) && !finalList.Contains(dt, StringComparer.OrdinalIgnoreCase))
            {
                finalList.Add(dt.Trim());
            }
        }

        using var elems = new MemoryStream();
        foreach (string tid in finalList)
        {
            byte[] pat = PropStruct("PrimaryAssetType", "PrimaryAssetType", Concat(PropName("Name", "MWMechTraitDataAsset"), FStr("None")));
            byte[] pan = PropName("PrimaryAssetName", tid);
            byte[] paid = PropStruct("ID", "PrimaryAssetId", Concat(pat, pan, FStr("None")));
            WriteBytes(elems, Concat(paid, FStr("None")));
        }

        byte[] newElemBytes = elems.ToArray();
        long delta = newElemBytes.LongLength - (long)oldInnerSize;

        byte[] output = new byte[orig.LongLength + delta];
        Buffer.BlockCopy(orig, 0, output, 0, elemStart);
        Buffer.BlockCopy(newElemBytes, 0, output, elemStart, newElemBytes.Length);
        Buffer.BlockCopy(orig, elemEnd, output, elemStart + newElemBytes.Length, orig.Length - elemEnd);

        WriteUInt64(output, pmdOuterSizeOffset, checked((ulong)((long)oldPmdOuter + delta)));
        WriteUInt32(output, pmdInnerCountOffset, checked((uint)((long)oldPmdInner + delta)));
        WriteUInt64(output, mtSizeOffset, checked((ulong)((long)oldMtSize + delta)));
        WriteUInt64(output, arrSizeOffset, checked((ulong)((long)oldArrSize + delta)));
        WriteUInt32(output, countOffset, checked((uint)finalList.Count));
        WriteUInt64(output, innerSizeOffset, checked((ulong)newElemBytes.LongLength));

        return output;
    }

    private static readonly object Mw5ProcCacheLock = new();
    private static long _mw5RunningCheckedTicks = 0;
    private static bool _mw5RunningCached = false;

    private static bool HasProcessNamed(string processName)
    {
        // Issue/bug is: Process.GetProcessesByName returns disposable Process instances that leaked native OS handles when unchecked.
        // Solution is: dispose every returned Process handle inside a finally block.
        Process[]? procs = null;
        try
        {
            procs = Process.GetProcessesByName(processName);
            return procs.Length > 0;
        }
        catch { return false; }
        finally
        {
            if (procs != null)
            {
                foreach (var p in procs)
                {
                    try { p.Dispose(); } catch { }
                }
            }
        }
    }

    public static bool IsMw5Running()
    {
        long nowTicks = DateTime.UtcNow.Ticks;
        lock (Mw5ProcCacheLock)
        {
            if (nowTicks - _mw5RunningCheckedTicks < TimeSpan.TicksPerMillisecond * 1500)
            {
                return _mw5RunningCached;
            }
        }
        bool running = HasProcessNamed("MechWarrior-Win64-Shipping") || HasProcessNamed("MW5Mercs");
        lock (Mw5ProcCacheLock)
        {
            _mw5RunningCached = running;
            _mw5RunningCheckedTicks = nowTicks;
        }
        return running;
    }

    private static void EnsureSaveWritable(string savePath)
    {
        if (string.IsNullOrWhiteSpace(savePath) || !File.Exists(savePath))
            throw new FileNotFoundException("Save file not found.", savePath);

        // Probe exclusive ReadWrite access BEFORE creating backups or temp files
        try
        {
            using var probe = new FileStream(savePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            string hint = IsMw5Running()
                ? "MechWarrior 5 is currently running and has this save file locked. Close MW5 (or return to the Main Menu) and try again."
                : "This save file is currently locked by another program (such as OneDrive or antivirus). Close any program using it and try again.";
            throw new IOException(hint);
        }
    }

    private static string GetSingleBackupPath(string savePath)
    {
        string dir = Path.GetDirectoryName(savePath) ?? AppContext.BaseDirectory;
        string stem = Path.GetFileNameWithoutExtension(savePath);
        if (stem.EndsWith("_Backup", StringComparison.OrdinalIgnoreCase))
            stem = stem[..^"_Backup".Length];
        return Path.Combine(dir, $"{stem}_Backup.sav");
    }

    private static void SyncBackupInCampaignJson(string savePath, string backupPath)
    {
        // Issue/bug is: MW5 reads in-game save names from Campaign.json, so a raw backup .sav either did not show with a clear name or stacked up.
        // Solution is: register or update one single <SaveFileName>_Backup entry in Campaign.json with "<InGameName>_Backup" as its display name.
        try
        {
            string? dir = Path.GetDirectoryName(savePath);
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return;
            string? campaignJson = Directory.GetFiles(dir, "Campaign.json", SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (string.IsNullOrWhiteSpace(campaignJson) || !File.Exists(campaignJson)) return;

            string origStem = Path.GetFileNameWithoutExtension(savePath);
            string bakStem = Path.GetFileNameWithoutExtension(backupPath);
            if (origStem.Equals(bakStem, StringComparison.OrdinalIgnoreCase)) return;

            var raw = File.ReadAllBytes(campaignJson);
            var root = JObject.Parse(Encoding.UTF8.GetString(raw).TrimStart((char)0xfeff));
            if (root["Saves"] is not JArray saves) throw new InvalidDataException("Missing campaign save record.");

            JObject? origEntry = null;
            int origIdx = -1;
            int existingBakIdx = -1;
            for (int i = 0; i < saves.Count; i++)
            {
                if (saves[i] is not JObject obj) continue;
                string sfn = obj["SaveFileName"]?.Value<string>() ?? "";
                if (sfn.Equals(origStem, StringComparison.OrdinalIgnoreCase)) { origEntry = obj; origIdx = i; }
                else if (sfn.Equals(bakStem, StringComparison.OrdinalIgnoreCase)) { existingBakIdx = i; }
            }
            if (origEntry == null) throw new InvalidDataException("Missing campaign save record.");

            var bakEntry = (JObject)origEntry.DeepClone();
            bakEntry["SaveFileName"] = bakStem;
            string origName = origEntry["Name"]?.Value<string>() ?? origStem;
            if (origName.EndsWith("_Backup", StringComparison.OrdinalIgnoreCase))
                origName = origName[..^"_Backup".Length];
            bakEntry["Name"] = origName + "_Backup";

            if (existingBakIdx >= 0) saves[existingBakIdx] = bakEntry;
            else saves.Insert(Math.Min(origIdx + 1, saves.Count), bakEntry);

            StageReplace(campaignJson, Encoding.UTF8.GetBytes(root.ToString(Formatting.Indented)), Digest(raw));
        }
        catch (Exception ex) { throw new IOException("Campaign.json update failed.", ex); }
    }

    // Issue/bug is: sessions could overwrite stale input or advertise a backup that was never made.
    // Solution is: bind writes to exact input bytes, validate staged output and report actual recovery state.
    internal static readonly object SaveGate = new();
    internal static string LastRevision = "", BackupWarning = "";
    internal static string Digest(byte[] data) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data));
    private static void Require(bool valid, string detail)
    {
        if (!valid) throw new InvalidDataException(detail);
    }

    private static void CheckInput(string path, byte[] original, string revision)
    {
        Require(Path.GetExtension(path).Equals(".sav", StringComparison.OrdinalIgnoreCase)
            && new FileInfo(path).LinkTarget == null, "Choose a regular .sav file.");
        Require(Digest(original) == revision, "Save changed since load. Reload it before editing.");
        ValidateSave(original);
    }

    internal static void ValidateSave(byte[] data)
    {
        // Issue/bug is: native MW5 property streams can begin directly with GameModeClass.
        // Solution is: accept a bounded class property or a GVAS envelope and verify the same nested structures.
        if (!data.AsSpan().StartsWith("GVAS"u8))
        {
            int pos = 0;
            Require(data.AsSpan().StartsWith(FStr("GameModeClass")), "Unrecognized MW5 save header.");
            pos = FStr("GameModeClass").Length;
            Require(ReadFString(data,ref pos) == "ObjectProperty" && pos + 9 <= data.Length,
                "Invalid GameModeClass property.");
            ulong size = BitConverter.ToUInt64(data,pos);
            pos += 9;
            Require(size >= 5 && size <= (ulong)(data.Length-pos), "Invalid game mode length.");
            int end = pos + (int)size;
            Require(!string.IsNullOrWhiteSpace(ReadFString(data,ref pos)) && pos == end &&
                IsValidGvasAsciiIdentifier(data,end), "Invalid GameModeClass boundary.");
        }
        VerifyGvasContainerBoundaries(data);
        var inv = ParseLayout(data);
        var roster = ResolveRosterContainerOffsets(data)!;
        Require(inv.InvObjSizeOffset + 9L + checked((long)inv.InvObjSize) <= roster.PmdInnerCountOffset + 4L + roster.PmdInnerCount,
            "Inventory exceeds PersistentModelData.");
        Require(GetPilotSkillSetPositions(data, roster.PrStart, roster.PrEnd, roster.PrCount).Count == roster.PrCount,
            "Pilot count does not match skill records.");
        CheckWrappers(data, roster);
    }

    // Issue/bug is: replacing the roster alone cannot validate mech changes.
    // Solution is: check nested size/count fields and walk every wrapper up to its own terminator.
    private static void CheckWrappers(byte[] data, RosterContainerOffsets roster)
    {
        int key = IndexOfAscii(data, "MechLoadoutWrappers\0", 0);
        if (key < 0) return;
        int ss = IndexOfAscii(data, "SaveStateModel\0", roster.PmdInnerCountOffset);
        Require(ss >= 0 && ss < key, "Missing save state.");
        int p = ss + "SaveStateModel\0".Length;
        Require(ReadFString(data, ref p) == "ObjectProperty", "Unexpected save state type.");
        int end = checked(p + 9 + (int)BitConverter.ToUInt64(data,p));
        Require(end <= roster.PmdInnerCountOffset + 4L + roster.PmdInnerCount && key < end, "Save state overflow.");
        p = key + "MechLoadoutWrappers\0".Length;
        Require(ReadFString(data, ref p) == "ArrayProperty", "Invalid mech array.");
        int size = checked((int)BitConverter.ToUInt64(data,p)); p += 8;
        Require(ReadFString(data,ref p) == "StructProperty", "Invalid mech element.");
        p++;
        int stop = checked(p + size);
        Require(stop <= end && size >= 4, "Mech array overflow.");
        int count = BitConverter.ToInt32(data,p); p += 4;
        Require(count >= 0 && count <= 512, "Unsupported mech count.");
        if (count == 0 && p == stop) return;
        Require(ReadFString(data,ref p) == "MechLoadoutWrappers" && ReadFString(data,ref p) == "StructProperty", "Invalid wrapper header.");
        int inner = checked((int)BitConverter.ToUInt64(data,p)); p += 8;
        _ = ReadFString(data,ref p); p += 17;
        Require(p + (long)inner == stop, "Wrapper length mismatch.");
        for (int i = 0; i < count; i++)
        {
            int start = p;
            int bd = IndexOfAscii(data,"ByteData\0",p);
            Require(bd >= p && bd < stop, "Missing mech ByteData.");
            p = bd + "ByteData\0".Length;
            Require(ReadFString(data,ref p) == "ArrayProperty", "Invalid ByteData.");
            int outer = checked((int)BitConverter.ToUInt64(data,p)); p += 8;
            Require(ReadFString(data,ref p) == "ByteProperty", "Invalid ByteData type.");
            p++;
            int bytes = BitConverter.ToInt32(data,p); p += 4;
            Require(bytes > 0 && outer == 4L + bytes && p + (long)bytes <= stop, "Mech payload size mismatch.");
            p += bytes;
            Require(ReadFString(data,ref p) == "None" && p <= stop, "Unsupported mech wrapper tail.");
            Require(WalkGvasPropertyListExact(data,start,p,"Mech wrapper",false,out var err),err);
        }
        Require(p == stop, "Mech wrapper count mismatch.");
    }

    private static void CheckRevision(string path, string revision)
    {
        Require(Digest(File.ReadAllBytes(path)) == revision, "Destination changed. Reload before writing.");
    }

    internal static void StageReplace(string path, byte[] bytes, string? expected, bool createOnly = false)
    {
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(true);
            }
            Require(File.ReadAllBytes(tmp).AsSpan().SequenceEqual(bytes), "Staging verification failed.");
            if (File.Exists(path) && new FileInfo(path).LinkTarget != null) throw new IOException("Linked destination refused.");
            if (expected != null) CheckRevision(path,expected);
            File.Move(tmp,path,overwrite: !createOnly);
        }
        finally { try { File.Delete(tmp); } catch (IOException) { } }
    }

    private static string CreateBackupAndWriteAtomically(string savePath, byte[] output, string revision, bool skipBackup = false, bool restoring = false)
    {
        ValidateSave(output);
        EnsureSaveWritable(savePath);
        string full = Path.GetFullPath(savePath);
        using var guard = new Mutex(false, "Bay9Save_" + Digest(Encoding.UTF8.GetBytes(Path.GetDirectoryName(full)!.ToUpperInvariant())));
        try { if (!guard.WaitOne(0)) throw new IOException("Another Bay9 save operation is running."); }
        catch (AbandonedMutexException) { guard.ReleaseMutex(); throw new IOException("Previous save interrupted. Reload and verify."); }
        try
        {
            LastRevision = BackupWarning = "";
            byte[] original = File.ReadAllBytes(full);
            Require(Digest(original) == revision && new FileInfo(full).LinkTarget == null, "Save changed. Reload it.");
            string bak = "";
            if (restoring)
            {
                bak = Path.ChangeExtension(full, "bak_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fffffff") + ".sav");
                StageReplace(bak, original, null, true);
            }
            else if (!skipBackup)
            {
                bak = GetSingleBackupPath(full);
                Require(!bak.Equals(full,StringComparison.OrdinalIgnoreCase), "Choose the original save before using Save With Backup.");
                lock (SessionBackupLock)
                {
                    // Issue/bug is: a damaged or externally replaced backup could silently satisfy Save With Backup.
                    // Solution is: recheck its exact contents before reusing a session snapshot.
                    if (SessionBackedUpSaves.TryGetValue(full, out var snapshot) && File.Exists(bak))
                        Require(new FileInfo(bak).LinkTarget == null && Digest(File.ReadAllBytes(bak)) == snapshot,
                            "Session backup changed. Check the backup and reload the save.");
                    else
                    {
                        StageReplace(bak, original, null);
                        SessionBackedUpSaves[full] = revision;
                        try { SyncBackupInCampaignJson(full,bak); }
                        catch (Exception ex) { BackupWarning = "Backup saved. Campaign listing failed: " + ex.Message; }
                    }
                }
            }
            StageReplace(full,output,revision);
            LastRevision = Digest(output);
            return bak;
        }
        finally { guard.ReleaseMutex(); }
    }

    // Issue/bug is: save progress parsing did not extract the player's current Star System or Inner Sphere region for tactical navigation.
    // Solution is: safely probe MWStarmap GVAS properties and sibling Campaign.json metadata with clean normalization and region inference.
    private static (string SystemName, string Region) ExtractCurrentSystemLocation(byte[] data, string? savePath)
    {
        static string CleanSystemToken(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string s = raw.Trim();
            if (s.Equals("None", StringComparison.OrdinalIgnoreCase) || s.Length < 2 || s.Length > 64) return "";
            if (s.Contains('/'))
            {
                s = s.Substring(s.LastIndexOf('/') + 1);
                int dot = s.IndexOf('.');
                if (dot > 0) s = s.Substring(0, dot);
            }
            string[] prefixes = { "StarSystem_", "StarSystemData_", "SS_", "System_", "Planet_", "Location_" };
            foreach (string pfx in prefixes)
            {
                if (s.StartsWith(pfx, StringComparison.OrdinalIgnoreCase))
                    s = s.Substring(pfx.Length);
            }
            s = s.Replace('_', ' ').Trim();
            if (s.Length < 2 || s.Equals("None", StringComparison.OrdinalIgnoreCase)) return "";
            // Reject raw 32-char hex GUIDs or pure numeric IDs
            if (s.Length >= 32 && s.All(c => Uri.IsHexDigit(c) || c == '-')) return "";
            if (s.All(char.IsDigit)) return "";
            return s;
        }

        static string InferRegionFromSystem(string sysName)
        {
            if (string.IsNullOrWhiteSpace(sysName)) return "";
            string low = sysName.ToLowerInvariant();
            if (low.Contains("de berry") || low.Contains("davion") || low.Contains("new avalon") || low.Contains("kestrel") || low.Contains("robinson"))
                return "Federated Suns";
            if (low.Contains("solaris"))
                return "Solaris VII (Lyran Space)";
            if (low.Contains("skye") || low.Contains("tharkad") || low.Contains("steiner") || low.Contains("lyran") || low.Contains("hesperus"))
                return "Lyran Commonwealth";
            if (low.Contains("tikonov") || low.Contains("sian") || low.Contains("sarna") || low.Contains("capellan") || low.Contains("liao"))
                return "Capellan Confederation";
            if (low.Contains("rasalhague") || low.Contains("alleghe") || low.Contains("tukayyid"))
                return "Free Rasalhague Republic";
            if (low.Contains("luthien") || low.Contains("kurita") || low.Contains("draconis") || low.Contains("benjamin") || low.Contains("pesht"))
                return "Draconis Combine";
            if (low.Contains("atreus") || low.Contains("marik") || low.Contains("free worlds"))
                return "Free Worlds League";
            if (low.Contains("periphery") || low.Contains("taurian") || low.Contains("canopus"))
                return "Periphery Border";
            return "";
        }

        string foundSystem = "";
        string[] modelAnchors =
        {
            "/Script/MechWarrior.MWStarmapModel\0",
            "/Script/MechWarrior.MWStarMapModel\0",
            "/Script/MechWarrior.MWStarmapState\0",
            "/Script/MechWarrior.MWTravelModel\0"
        };
        int searchStart = -1;
        int searchEnd = data.Length;
        foreach (string anchor in modelAnchors)
        {
            int idx = IndexOfAscii(data, anchor, 0);
            if (idx >= 0)
            {
                searchStart = idx;
                searchEnd = Math.Min(data.Length, idx + 65536);
                break;
            }
        }

        string[] propKeys =
        {
            "CurrentStarSystemName\0",
            "CurrentStarSystem\0",
            "CurrentStarSystemId\0",
            "CurrentSystemName\0",
            "CurrentSystem\0",
            "LastVisitedStarSystem\0",
            "StarSystemName\0"
        };

        int scanFrom = searchStart >= 0 ? searchStart : 0;
        int scanTo = searchStart >= 0 ? searchEnd : Math.Min(data.Length, 262144);

        foreach (string prop in propKeys)
        {
            int pos = IndexOfAscii(data, prop, scanFrom);
            if (pos < 0 || pos >= scanTo) continue;
            int q = pos + prop.Length;
            string pType = ReadFString(data, ref q);
            if ((pType == "NameProperty" || pType == "StrProperty") && q + 9 < scanTo)
            {
                q += 9;
                string val = CleanSystemToken(ReadFString(data, ref q));
                if (!string.IsNullOrEmpty(val))
                {
                    foundSystem = val;
                    break;
                }
            }
            else if (pType == "StructProperty" && q + 16 < scanTo)
            {
                int pan = IndexOfAscii(data, "PrimaryAssetName\0", q);
                if (pan >= q && pan < Math.Min(scanTo, q + 256))
                {
                    int pq = pan + "PrimaryAssetName\0".Length;
                    if (ReadFString(data, ref pq) == "NameProperty" && pq + 9 < scanTo)
                    {
                        pq += 9;
                        string val = CleanSystemToken(ReadFString(data, ref pq));
                        if (!string.IsNullOrEmpty(val))
                        {
                            foundSystem = val;
                            break;
                        }
                    }
                }
            }
        }

        // Fallback to sibling Campaign.json if it records a StarSystem / Location field for this save
        if (string.IsNullOrEmpty(foundSystem) && !string.IsNullOrWhiteSpace(savePath))
        {
            try
            {
                string? dir = Path.GetDirectoryName(savePath);
                string fileName = Path.GetFileName(savePath);
                string stem = Path.GetFileNameWithoutExtension(savePath);
                if (!string.IsNullOrWhiteSpace(dir))
                {
                    string cj = Path.Combine(dir, "Campaign.json");
                    if (File.Exists(cj))
                    {
                        var jobj = JObject.Parse(File.ReadAllText(cj, Encoding.UTF8));
                        if (jobj["Saves"] is JArray arr)
                        {
                            foreach (var tok in arr)
                            {
                                if (tok is not JObject so) continue;
                                string sfn = (so["SaveFileName"]?.Value<string>() ?? "").Trim();
                                if (!sfn.Equals(stem, StringComparison.OrdinalIgnoreCase) && !sfn.Equals(fileName, StringComparison.OrdinalIgnoreCase))
                                    continue;
                                foreach (string k in new[] { "StarSystem", "CurrentStarSystem", "CurrentSystem", "PlanetName", "Location" })
                                {
                                    string v = CleanSystemToken(so[k]?.Value<string>() ?? "");
                                    if (!string.IsNullOrEmpty(v))
                                    {
                                        foundSystem = v;
                                        break;
                                    }
                                }
                                break;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        string region = InferRegionFromSystem(foundSystem);
        return (foundSystem, region);
    }

    private static SaveCampaignProgressDto ParseCampaignProgress(byte[] data, bool cantinasLocked, string? savePath = null)
    {
        var dto = new SaveCampaignProgressDto();
        var curDt = new DateTime(3015, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var (curSys, curReg) = ExtractCurrentSystemLocation(data, savePath);
        dto.CurrentSystemName = curSys;
        dto.CurrentRegion = curReg;

        // 1. Decode exact in-game date from MWTimelineModel (StartingDateTicks + TotalTimeElapsed days)
        int tlStart = IndexOfAscii(data, "/Script/MechWarrior.MWTimelineModel\0", 0);
        if (tlStart >= 0)
        {
            int tlEnd = Math.Min(data.Length, tlStart + 8192);
            long ticks = 0;
            int elapsedDays = 0;

            int sdt = IndexOfAscii(data, "StartingDateTicks\0", tlStart);
            if (sdt >= tlStart && sdt < tlEnd)
            {
                int p = sdt + "StartingDateTicks\0".Length;
                if (ReadFString(data, ref p) == "Int64Property" && p + 17 <= tlEnd)
                {
                    p += 9;
                    ticks = BitConverter.ToInt64(data, p);
                }
            }
            int tte = IndexOfAscii(data, "TotalTimeElapsed\0", tlStart);
            if (tte >= tlStart && tte < tlEnd)
            {
                int p = tte + "TotalTimeElapsed\0".Length;
                if (ReadFString(data, ref p) == "IntProperty" && p + 13 <= tlEnd)
                {
                    p += 9;
                    elapsedDays = BitConverter.ToInt32(data, p);
                }
            }

            if (ticks > 0 && ticks < DateTime.MaxValue.Ticks)
            {
                try
                {
                    var startDt = new DateTime(ticks, DateTimeKind.Utc);
                    curDt = startDt.AddDays(Math.Max(0, elapsedDays));
                    dto.StartDateDisplay = startDt.ToString("MMMM d, yyyy");
                    dto.CurrentDateDisplay = curDt.ToString("MMMM d, yyyy");
                    dto.CurrentYear = curDt.Year;
                    dto.DaysElapsed = Math.Max(0, elapsedDays);
                }
                catch { }
            }
        }

        // 2. Read Active & Tracked Objectives from MWMetagameObjectiveModel
        int moStart = IndexOfAscii(data, "/Script/MechWarrior.MWMetagameObjectiveModel\0", 0);
        if (moStart >= 0)
        {
            int moEnd = IndexOfAscii(data, "/Script/MechWarrior.MWSaveStateModel\0", moStart);
            if (moEnd < moStart) moEnd = Math.Min(data.Length, moStart + 32768);
            int cur = moStart;
            while (cur < moEnd)
            {
                int pan = IndexOfAscii(data, "PrimaryAssetName\0", cur);
                if (pan < 0 || pan >= moEnd) break;
                int q = pan + "PrimaryAssetName\0".Length;
                if (ReadFString(data, ref q) == "NameProperty" && q + 9 < moEnd)
                {
                    q += 9;
                    string objId = ReadFString(data, ref q);
                    if (!string.IsNullOrWhiteSpace(objId) && !objId.Equals("None", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!dto.ActiveObjectives.Contains(objId, StringComparer.OrdinalIgnoreCase))
                            dto.ActiveObjectives.Add(objId);
                    }
                }
                cur = q;
            }
            int trk = IndexOfAscii(data, "TrackedObjectiveId\0", moStart);
            if (trk >= moStart && trk < moEnd)
            {
                int pan = IndexOfAscii(data, "PrimaryAssetName\0", trk);
                if (pan >= trk && pan < moEnd)
                {
                    int q = pan + "PrimaryAssetName\0".Length;
                    if (ReadFString(data, ref q) == "NameProperty" && q + 9 < moEnd)
                    {
                        q += 9;
                        string tid = ReadFString(data, ref q);
                        if (!string.IsNullOrWhiteSpace(tid) && !tid.Equals("None", StringComparison.OrdinalIgnoreCase))
                            dto.TrackedObjective = tid;
                    }
                }
            }
        }

        // 3. Read Campaign History EventNames from MWCampaignArcModel
        int caStart = IndexOfAscii(data, "/Script/MechWarrior.MWCampaignArcModel\0", 0);
        if (caStart >= 0)
        {
            int caEnd = IndexOfAscii(data, "/Script/MechWarrior.MWDialogueModel\0", caStart);
            if (caEnd < caStart) caEnd = Math.Min(data.Length, caStart + 163840);
            int cur = caStart;
            while (cur < caEnd && dto.HistoryEvents.Count < 400)
            {
                int ev = IndexOfAscii(data, "EventName\0", cur);
                if (ev < 0 || ev >= caEnd) break;
                int q = ev + "EventName\0".Length;
                if (ReadFString(data, ref q) == "NameProperty" && q + 9 < caEnd)
                {
                    q += 9;
                    string evName = ReadFString(data, ref q);
                    if (!string.IsNullOrWhiteSpace(evName) && !evName.Equals("None", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!dto.HistoryEvents.Contains(evName, StringComparer.OrdinalIgnoreCase))
                            dto.HistoryEvents.Add(evName);
                    }
                }
                cur = q;
            }
        }

        bool HasEv(params string[] tokens) => dto.HistoryEvents.Any(e => tokens.Any(t => e.Contains(t, StringComparison.OrdinalIgnoreCase)));

        string FormatDaysSpan(int totalDays)
        {
            if (totalDays <= 0) return "Now";
            if (totalDays < 60) return $"{totalDays} day(s)";
            int yrs = totalDays / 365;
            int mos = (totalDays % 365) / 30;
            if (yrs > 0 && mos > 0) return $"{yrs} yr, {mos} mo ({totalDays:N0} days)";
            if (yrs > 0) return $"{yrs} yr ({totalDays:N0} days)";
            return $"{mos} mo ({totalDays:N0} days)";
        }

        void AddTimedDlc(string id, string title, DateTime triggerDt, DateTime? deadlineDt, bool isCompleted, bool isActive, string descUpcoming, string descActive, string descDone, string descMissed)
        {
            string winStr = deadlineDt.HasValue
                ? $"Trigger: {triggerDt:MMM d, yyyy} | Deadline: {deadlineDt.Value:MMM d, yyyy}"
                : $"Trigger: {triggerDt:MMM d, yyyy} (No Hard Expiry)";

            string status, countdown, urgency = "Normal", summary;
            int daysToTrigger = (int)Math.Ceiling((triggerDt - curDt).TotalDays);
            int daysToDeadline = deadlineDt.HasValue ? (int)Math.Ceiling((deadlineDt.Value - curDt).TotalDays) : int.MaxValue;

            if (isCompleted)
            {
                status = "Completed";
                countdown = "Completed";
                summary = descDone;
            }
            else if (isActive)
            {
                status = "Active";
                countdown = deadlineDt.HasValue && daysToDeadline > 0 ? $"{FormatDaysSpan(daysToDeadline)} until deadline" : "In Progress";
                urgency = (deadlineDt.HasValue && daysToDeadline <= 180) ? "Urgent" : "Normal";
                summary = descActive;
            }
            else if (daysToTrigger > 0)
            {
                status = "Upcoming";
                countdown = $"{FormatDaysSpan(daysToTrigger)} until trigger";
                // Issue/bug is: 180-day warnings left too little calendar buffer for long Mech refits and StarMap jumps before time-gated DLCs.
                // Solution is: warn 365 days (1 full year) in advance and escalate to Urgent inside 90 days.
                if (daysToTrigger <= 90)
                {
                    urgency = "Urgent";
                    summary = $"IMMINENT ({daysToTrigger} days away): wrap up refits and stay near the conflict zone so you do not miss {title}.";
                }
                else if (daysToTrigger <= 365)
                {
                    urgency = "Approaching";
                    summary = $"EARLY WARNING ({daysToTrigger} days away): less than 1 year until {title} triggers. Plan Mech refits and StarMap jumps accordingly.";
                }
                else
                {
                    summary = descUpcoming;
                }
            }
            else if (!deadlineDt.HasValue || daysToDeadline >= 0)
            {
                status = "Available";
                if (deadlineDt.HasValue)
                {
                    countdown = $"{FormatDaysSpan(daysToDeadline)} left before deadline!";
                    urgency = "Urgent";
                    summary = $"IN WINDOW NOW ({daysToDeadline} days left before {deadlineDt.Value:MMM d, yyyy})! Check your Priority Transmissions so you do not miss this DLC.";
                }
                else
                {
                    countdown = "Unlocked (No Expiry)";
                    summary = descActive;
                }
            }
            else
            {
                status = "Missed";
                countdown = $"Window closed {FormatDaysSpan(-daysToDeadline)} ago";
                summary = descMissed;
            }

            dto.DlcPathways.Add(new DlcPathwayDto
            {
                Id = id, Title = title, Window = winStr, Status = status,
                Countdown = countdown, Urgency = urgency, Summary = summary,
                DaysToTrigger = daysToTrigger,
                DaysToDeadline = deadlineDt.HasValue ? daysToDeadline : null,
                HasExpiry = deadlineDt.HasValue
            });
        }

        // 4. Build Read-Only DLC & Quest Pathway Cards (Base Game + ALL 9 Official MW5 DLCs)
        dto.DlcPathways.Add(new DlcPathwayDto
        {
            Id = "base",
            Title = "Base Game: Main Campaign",
            Window = "3015+ (No Hard Expiry)",
            Status = HasEv("A3MFinal_Complete", "CampaignComplete", "MainCampaign_Complete") ? "Completed" : "Active",
            Countdown = HasEv("Act1_Complete") ? "Act 1 Complete" : "Act 1 Starter Arc",
            Urgency = "Normal",
            Summary = HasEv("Act1_Complete") ? "Act 1 complete; continuing Main Campaign story arc across the Inner Sphere." : "Early Act 1 starter arc (finish A1M1-A1M4 in De Berry to unlock full StarMap travel)."
        });

        dto.DlcPathways.Add(new DlcPathwayDto
        {
            Id = "dlc1",
            Title = "DLC 1: Heroes of the Inner Sphere",
            Window = "3015+ (No Hard Expiry)",
            Status = "Available",
            Countdown = !cantinasLocked ? "Active & Cantinas Unlocked" : "3015+ (Opens After Starter Arc)",
            Urgency = "Normal",
            Summary = !cantinasLocked
                ? "Cantinas and all 7 Hero High Reward Questlines are active across the Inner Sphere."
                : "3015+ content ready. Complete Act 1 starter missions to open full StarMap travel, Cantinas, and Hero quests."
        });

        AddTimedDlc(
            "dlc2", "DLC 2: Legend of the Kestrel Lancers",
            new DateTime(3026, 4, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(3028, 10, 1, 0, 0, 0, DateTimeKind.Utc),
            HasEv("DLC2_Act3_Complete", "DLC2_Complete", "Kestrel_Complete"),
            HasEv("DLC2_Act1", "DLC2_Act2", "DLC2_Prologue_Start"),
            "14-mission Fourth Succession War campaign (Operation GALAHAD & Tikonov). Priority Transmission arrives April 1, 3026 (deadline October 1, 3028).",
            "Fourth Succession War campaign is active.",
            "Fourth Succession War / Kestrel Lancers campaign completed.",
            "Window closed October 1, 3028. Use MW5's Import Career Save into a Kestrel Lancers Career Start to play it safely."
        );

        dto.DlcPathways.Add(new DlcPathwayDto
        {
            Id = "dlc3",
            Title = "DLC 3: Call to Arms",
            Window = "3015+ (No Hard Expiry)",
            Status = HasEv("DLC3_Complete", "CallToArms_Complete") ? "Completed" : "Available",
            Countdown = !cantinasLocked ? "Available Now (Lyran / Skye)" : "3015+ (Opens After Starter Arc)",
            Urgency = "Normal",
            Summary = "5-mission High Reward Quest chain with the Independent People of Skye to capture the Hatchetman & melee weapons."
        });

        AddTimedDlc(
            "dlc4", "DLC 4: Rise of Rasalhague",
            new DateTime(3031, 8, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(3034, 2, 1, 0, 0, 0, DateTimeKind.Utc),
            HasEv("DLC4_Complete", "Rasalhague_Complete"),
            HasEv("DLC4_Start", "Rasalhague_Act"),
            "12-mission Free Rasalhague Republic independence campaign (Crusader Mech, Rival Mercs & Bounty Hunter). Triggers August 1, 3031 (deadline February 1, 3034).",
            "Rise of Rasalhague campaign is active.",
            "Rise of Rasalhague campaign completed.",
            "Window closed February 1, 3034. Use MW5's Import Career Save into a Rise of Rasalhague Career Start to play it safely."
        );

        AddTimedDlc(
            "dlc5", "DLC 5: The Dragon's Gambit",
            new DateTime(3038, 10, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(3039, 4, 1, 0, 0, 0, DateTimeKind.Utc),
            HasEv("DLC5_Complete", "DragonsGambit_Complete"),
            HasEv("DLC5_Start", "DragonsGambit"),
            "15-mission War of 3039 Kurita campaign with the 5th Amphigean Light Assault Group. Short 6-month window: October 1, 3038 to April 1, 3039.",
            "The Dragon's Gambit campaign is active.",
            "The Dragon's Gambit campaign completed.",
            "Window closed April 1, 3039. Use MW5's Import Career Save into a Dragon's Gambit Career Start to play it safely."
        );

        AddTimedDlc(
            "dlc6", "DLC 6: Solaris Showdown",
            new DateTime(3040, 4, 1, 0, 0, 0, DateTimeKind.Utc),
            null,
            HasEv("DLC6_Complete", "Solaris_Complete"),
            HasEv("ActSolaris7_Start", "DLC6_Start"),
            "Duncan Fisher Solaris VII tournament campaign (Loader King Mech & Arena Fame). Triggers April 1, 3040.",
            "Solaris VII Arena contracts and Duncan Fisher tournament arc are active.",
            "Solaris Showdown campaign completed.",
            ""
        );

        AddTimedDlc(
            "dlc7", "DLC 7: Shadow of Kerensky",
            new DateTime(3049, 9, 16, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(3052, 5, 1, 0, 0, 0, DateTimeKind.Utc),
            HasEv("DLC7_Complete", "ShadowOfKerensky_Complete"),
            HasEv("DLC7_Start", "HuntingParty", "ClanInvasion_Start"),
            "12-mission Clan Invasion campaign + Hunting Party prologue (Clan Wolf, OmniMechs & Clan tech). Priority Transmission triggers September 16, 3049.",
            "Shadow of Kerensky Clan Invasion campaign is active.",
            "Shadow of Kerensky campaign completed.",
            "Clan Invasion campaign window passed (3052). Use MW5's Import Career Save into a Shadow of Kerensky Career Start to play it safely."
        );

        AddTimedDlc(
            "dlc8", "DLC 8: Chaos Reign",
            new DateTime(3051, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(3058, 12, 31, 0, 0, 0, DateTimeKind.Utc),
            HasEv("DLC8_Complete", "ChaosReign_Complete"),
            HasEv("DLC8_Start", "ChaosReign"),
            "Post-Tukayyid Clan intel & Guerrilla Warfare questlines across 3051-3058 (Sunder, OmniMechs & Battle Armor).",
            "Chaos Reign questlines and Guerrilla Warfare contracts are active.",
            "Chaos Reign campaign completed.",
            "Chaos Reign era window passed (3058). Use MW5's Import Career Save into a Chaos Reign Career Start."
        );

        AddTimedDlc(
            "dlc9", "DLC 9: Ashes & Ascension",
            new DateTime(3058, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            null,
            HasEv("DLC9_Complete", "AshesAndAscension_Complete"),
            HasEv("DLC9_Start", "AshesAndAscension"),
            "18-mission Inner Sphere offensive against the Clans (13 new Mechs & Inner Sphere OmniMechs). Triggers in the post-3058 era.",
            "Ashes & Ascension Inner Sphere offensive campaign is available.",
            "Ashes & Ascension campaign completed.",
            ""
        );

        return dto;
    }

    public static List<object> ListBackupsForSave(string savePath)
    {
        var list = new List<object>();
        if (string.IsNullOrWhiteSpace(savePath)) return list;
        string? dir = Path.GetDirectoryName(savePath);
        string stem = Path.GetFileNameWithoutExtension(savePath);
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return list;

        var candidates = new List<string>();
        string singleBak = GetSingleBackupPath(savePath);
        if (File.Exists(singleBak)) candidates.Add(singleBak);
        candidates.AddRange(Directory.GetFiles(dir, $"{stem}.bak_*.sav", SearchOption.TopDirectoryOnly));
        string legacySavBak = Path.Combine(dir, $"{stem}.sav.bak");
        if (File.Exists(legacySavBak)) candidates.Add(legacySavBak);

        foreach (string fp in candidates.Where(x => IsBackupFor(savePath,x)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var fi = new FileInfo(fp);
            list.Add(new
            {
                fileName = fi.Name,
                fullPath = fi.FullName,
                modified = fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"),
                sizeKb = Math.Max(1, fi.Length / 1024)
            });
        }
        return list.OrderByDescending(x => ((dynamic)x).modified).ToList();
    }

    public static string RestoreBackup(string savePath, string backupPath, string revision)
    {
        if (string.IsNullOrWhiteSpace(savePath) || !File.Exists(savePath))
            throw new FileNotFoundException("Target save file not found.", savePath);
        if (string.IsNullOrWhiteSpace(backupPath) || !File.Exists(backupPath))
            throw new FileNotFoundException("Backup file not found.", backupPath);

        string saveDir = Path.GetFullPath(Path.GetDirectoryName(savePath) ?? "");
        string bakDir = Path.GetFullPath(Path.GetDirectoryName(backupPath) ?? "");
        string bakName = Path.GetFileName(backupPath);
        bool validBak = bakName.EndsWith("_Backup.sav", StringComparison.OrdinalIgnoreCase) || bakName.EndsWith(".sav.bak", StringComparison.OrdinalIgnoreCase) || bakName.Contains(".bak_", StringComparison.OrdinalIgnoreCase);
        if (!saveDir.Equals(bakDir, StringComparison.OrdinalIgnoreCase) || !validBak)
            throw new InvalidOperationException("Backup file must be a valid backup file in the same save folder.");

        // Issue/bug is: name suffix alone accepted another save's backup.
        // Solution is: verify exact membership, exclude self and preserve the previous file on restore.
        Require(IsBackupFor(savePath,backupPath) && new FileInfo(backupPath).LinkTarget == null,
            "Select a backup belonging to this save.");
        EnsureSaveWritable(savePath);
        byte[] restoredBytes = File.ReadAllBytes(backupPath);
        return CreateBackupAndWriteAtomically(savePath, restoredBytes, revision, restoring: true);
    }

    private static bool IsBackupFor(string save, string target)
    {
        var name = Path.GetFileName(target);
        var stem = Path.GetFileNameWithoutExtension(save);
        return Path.GetExtension(save).Equals(".sav",StringComparison.OrdinalIgnoreCase)
            && !Path.GetFullPath(save).Equals(Path.GetFullPath(target),StringComparison.OrdinalIgnoreCase)
            && Regex.IsMatch(name, "^"+Regex.Escape(stem)+@"(?:_Backup\.sav|\.sav\.bak|\.bak_[^/\\]+\.sav)\z",RegexOptions.IgnoreCase);
    }

    public static int PruneOldBackups(string savePath, int keepLatest = 0, bool deleteAll = false, string? specificBackupPath = null)
    {
        // Issue/bug is: backup cleanup only removed legacy .bak_*.sav files and left <SaveName>_Backup.sav undeletable from the UI.
        // Solution is: support deleting a specific backup file, deleting all backups for the save, or pruning older backups beyond keepLatest while verifying directory and stem boundaries.
        if (string.IsNullOrWhiteSpace(savePath)) return 0;
        string? dir = Path.GetDirectoryName(savePath);
        string stem = Path.GetFileNameWithoutExtension(savePath);
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return 0;
        string fullDir = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (!string.IsNullOrWhiteSpace(specificBackupPath))
        {
            string fullTarget = Path.GetFullPath(specificBackupPath);
            string targetDir = (Path.GetDirectoryName(fullTarget) ?? "").TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string targetName = Path.GetFileName(fullTarget);
            bool isAllowedBackup = targetDir.Equals(fullDir, StringComparison.OrdinalIgnoreCase)
                && IsBackupFor(savePath, fullTarget);
            if (isAllowedBackup && File.Exists(fullTarget))
            {
                try { File.Delete(fullTarget); return 1; } catch { return 0; }
            }
            return 0;
        }

        var files = Directory.GetFiles(dir, $"{stem}.bak_*.sav", SearchOption.TopDirectoryOnly)
            .Select(f => new FileInfo(f))
            .ToList();
        string legacySavBak = Path.Combine(dir, $"{stem}.sav.bak");
        if (File.Exists(legacySavBak)) files.Add(new FileInfo(legacySavBak));
        string singleBackup = Path.Combine(dir, $"{stem}_Backup.sav");
        if (deleteAll && File.Exists(singleBackup)) files.Add(new FileInfo(singleBackup));

        var ordered = files.OrderByDescending(f => f.LastWriteTimeUtc).ToList();
        var toDelete = deleteAll ? ordered : ordered.Skip(Math.Max(0, keepLatest)).ToList();

        int deleted = 0;
        foreach (var fi in toDelete)
        {
            try { fi.Delete(); deleted++; } catch { }
        }
        return deleted;
    }

    private static byte[] ResolveGuidBytes(string? hex)
    {
        if (!string.IsNullOrWhiteSpace(hex) && hex.Length == 32) { try { return Convert.FromHexString(hex); } catch { } }
        return Guid.NewGuid().ToByteArray();
    }

    private static byte[] FStr(string s)
    {
        byte[] utf8 = Encoding.UTF8.GetBytes(s);
        byte[] res = new byte[4 + utf8.Length + 1];
        BitConverter.GetBytes(utf8.Length + 1).CopyTo(res, 0);
        Buffer.BlockCopy(utf8, 0, res, 4, utf8.Length);
        return res;
    }

    private static byte[] PropName(string name, string val) { byte[] v = FStr(val); return Concat(FStr(name), FStr("NameProperty"), BitConverter.GetBytes((ulong)v.Length), new byte[] { 0 }, v); }
    private static byte[] PropInt32(string name, int val) => Concat(FStr(name), FStr("IntProperty"), BitConverter.GetBytes((ulong)4), new byte[] { 0 }, BitConverter.GetBytes(val));
    private static byte[] PropInt64(string name, long val) => Concat(FStr(name), FStr("Int64Property"), BitConverter.GetBytes((ulong)8), new byte[] { 0 }, BitConverter.GetBytes(val));
    private static byte[] PropEnum(string name, string enumType, string val) { byte[] v = FStr(val); return Concat(FStr(name), FStr("EnumProperty"), BitConverter.GetBytes((ulong)v.Length), FStr(enumType), new byte[] { 0 }, v); }
    private static byte[] PropStruct(string name, string structType, byte[] payload) => Concat(FStr(name), FStr("StructProperty"), BitConverter.GetBytes((ulong)payload.Length), FStr(structType), ZeroGuid16, new byte[] { 0 }, payload);

    private static byte[] Concat(params byte[][] parts)
    {
        byte[] buf = new byte[parts.Sum(p => p.Length)];
        int off = 0;
        foreach (var p in parts) { Buffer.BlockCopy(p, 0, buf, off, p.Length); off += p.Length; }
        return buf;
    }

    private static void WriteBytes(MemoryStream ms, byte[] b) => ms.Write(b, 0, b.Length);
    private static void WriteUInt32(byte[] buf, int off, uint val) => BitConverter.GetBytes(val).CopyTo(buf, off);
    private static void WriteUInt64(byte[] buf, int off, ulong val) => BitConverter.GetBytes(val).CopyTo(buf, off);

    private static string ReadFString(byte[] buf, ref int pos)
    {
        // Issue/bug is: malformed string lengths could overflow a cursor or mask truncation.
        // Solution is: validate the encoded range before decoding either native string format.
        Require(pos >= 0 && pos <= buf.Length-4, "Truncated string length.");
        int n = BitConverter.ToInt32(buf,pos); pos += 4;
        if (n==0) return "";
        int unit = n>0?1:2;
        long bytes = Math.Abs((long)n)*unit;
        Require(bytes<=buf.Length-pos, "String outside save.");
        string result = (n>0?Encoding.UTF8:Encoding.Unicode).GetString(buf,pos,(int)bytes-unit);
        pos += (int)bytes;
        return result;
    }

    private static int IndexOfAscii(byte[] haystack, string needle, int start)
    {
        byte[] nb = Encoding.ASCII.GetBytes(needle);
        int limit = haystack.Length - nb.Length;
        for (int i = start; i <= limit; i++)
        {
            bool ok = true;
            for (int j = 0; j < nb.Length; j++) if (haystack[i + j] != nb[j]) { ok = false; break; }
            if (ok) return i;
        }
        return -1;
    }
}

internal static class Program
{
    private const string ZeroAesKey = "0x0000000000000000000000000000000000000000000000000000000000000000";

    private static readonly object ScanLock = new();
    private static ScanProgressState CurrentScan = new();
    private static readonly ManualResetEventSlim ShutdownEvent = new(false);
    private static long LastHeartbeatTicks = DateTime.UtcNow.Ticks;
    private static int ActiveSseClients = 0;
    private static volatile bool HasSeenClient = false;

    private static readonly string[] SkipPathFragments =
    {
        "/textures/", "/meshes/", "/materials/", "/audio/", "/sounds/", "/wwise/",
        "/animations/", "/vfx/", "/particles/", "/levels/", "/maps/", "/ui/",
        "/icons/", "/cinematics/", "/effects/", "/fonts/", "/decals/", "/shaders/",
        "/physics/", "/foliage/", "/landscape/", "/lighting/", "/environment/", "/biomes/"
    };

    private static readonly string[] CandidatePathHints =
    {
        "weapon", "ammo", "equipment", "heatsink", "mech", "chassis", "_mda",
        "item", "gear", "engine", "gyro", "armor", "structure", "masc", "ecm",
        "bap", "jumpjet", "actuator", "cockpit", "sensor", "quirk", "upgrade",
        "module", "component", "targeting", "supercharger", "zat", "zulu",
        "cheat", "yaml", "yaw", "yaec", "yalm", "yasv", "clan", "dataasset", "loadout", "pilottrait", "trait", "portrait"
    };

    private static readonly string[] DisplayNameKeys =
    {
        "DisplayName", "UIName", "FriendlyName", "MechName", "ChassisName",
        "VariantName", "Name", "ShortName", "Title", "ItemName", "WeaponName"
    };

    private static readonly string[] DescriptionKeys =
    {
        "Description", "MechDescription", "ChassisDescription", "ToolTip", "Tooltip",
        "FlavorText", "Lore", "Details", "Summary", "QuirkDescription",
        "ShortDescription", "LongDescription"
    };

    private static readonly string[] StatKeys =
    {
        "Tons", "Weight", "Tonnage", "MaxTonnage", "Mass", "FreeTonnage",
        "Slots", "CriticalSlots", "Capacity", "AmmoPerTon", "ShotsPerTon",
        "AmmoType", "AmmoClass", "WeaponType", "WeaponSize", "EquipmentType",
        "TechBase", "TechLevel", "Manufacturer", "IntroDate", "ShortName",
        "Damage", "BaseDamage", "Heat", "HeatGenerated", "Cooldown", "RateOfFire",
        "Range", "OptimalRange", "MinRange", "MaxRange", "ProjectileSpeed",
        "Tier", "Level", "WeaponTier", "Cost", "CbillCost", "BaseCost",
        "Armor", "MaxArmor", "Speed", "MaxSpeed", "TopSpeed", "EngineRating",
        "Cooling", "HeatCapacity", "Role", "bExplodes", "ExplosionDamagePerRound", "bMechEquippable"
    };

    private static readonly string[] NestedContainerKeys =
    {
        "MechData", "MutableMechData", "Stats", "StatsData", "ChassisData", "WeaponStats"
    };

    public static int Main(string[] args)
    {
        if (args.Any(a => a.Equals("--cli", StringComparison.OrdinalIgnoreCase))) return RunCli(args);
        return RunLocalAppServer();
    }

    private static int RunLocalAppServer()
    {
        Console.WriteLine("======================================================");
        // Issue/bug is: console startup banner still showed the old MW5ModScanner name.
        // Solution is: display Bay9 in the startup banner.
        Console.WriteLine("  Bay9 - MW5 Mod Scanner & Native Save Editor (.NET 11)");
        Console.WriteLine("======================================================");

        byte[]? embeddedHtml = LoadEmbeddedHtmlBytes();
        string? uiPath = FindDecoderHtmlPath();
        if (embeddedHtml == null && uiPath == null)
        {
            System.Windows.Forms.MessageBox.Show(
                // Issue/bug is: missing-UI error message still referenced MW5ModScanner.exe.
                // Solution is: reference Bay9.exe.
                "Could not find mw5_decoder.html embedded or next to Bay9.exe.",
                "MW5 Tactical Command",
                System.Windows.Forms.MessageBoxButtons.OK,
                System.Windows.Forms.MessageBoxIcon.Error);
            return 1;
        }

        HttpListener? listener = null;
        int port = 5055;
        for (int p = 5055; p <= 5065; p++)
        {
            try
            {
                var candidate = new HttpListener();
                candidate.Prefixes.Add($"http://127.0.0.1:{p}/");
                candidate.Start();
                PreWarmFileDialogsAsync();
                LiveOverlayService.Initialize(GetDefaultSaveGamesDir());
                listener = candidate;
                port = p;
                break;
            }
            catch { }
        }

        if (listener == null)
        {
            Console.WriteLine("ERROR: Could not bind a local port between 5055 and 5065.");
            Console.Write("Press ENTER to close...");
            Console.ReadLine();
            return 1;
        }

        string url = $"http://127.0.0.1:{port}/";
        Console.WriteLine($"UI File     : {uiPath}");
        Console.WriteLine($"Local App   : {url}");
        Console.WriteLine("Keep this window open while using the app (close it or click Exit App when finished).");

        LaunchAppWindow(url);

        _ = Task.Run(async () =>
        {
            while (listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = await listener.GetContextAsync(); }
                catch { break; }
                _ = Task.Run(() => HandleRequest(ctx, uiPath, embeddedHtml));
            }
        });

        // Issue/bug is: Edge and Chrome throttle background setInterval heartbeats to 60s, tripping the 20s idle shutdown and causing Failed to fetch.
        // Solution is: keep the local server alive while any /api/events SSE client stays connected.
        _ = Task.Run(async () =>
        {
            while (!ShutdownEvent.IsSet)
            {
                await Task.Delay(3000);
                if (!HasSeenClient) continue;
                bool scanning;
                lock (ScanLock) { scanning = CurrentScan.Running; }
                if (scanning || Volatile.Read(ref ActiveSseClients) > 0 || LiveOverlayService.ShouldKeepAppAlive())
                {
                    Interlocked.Exchange(ref LastHeartbeatTicks, DateTime.UtcNow.Ticks);
                    continue;
                }
                var elapsed = DateTime.UtcNow - new DateTime(Interlocked.Read(ref LastHeartbeatTicks), DateTimeKind.Utc);
                if (elapsed.TotalSeconds > 15)
                {
                    ShutdownEvent.Set();
                    break;
                }
            }
        });

        Console.CancelKeyPress += (_, e) => { e.Cancel = true; ShutdownEvent.Set(); };
        ShutdownEvent.Wait();
        try { LiveOverlayService.Shutdown(); } catch { }
        try { listener.Stop(); } catch { }
        return 0;
    }

    private static void LaunchAppWindow(string url)
    {
        string[] browserCandidates =
        {
            @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
            @"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
            @"C:\Program Files\Google\Chrome\Application\chrome.exe",
            @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe"
        };

        string? browser = browserCandidates.FirstOrDefault(File.Exists);
        try
        {
            if (browser != null)
            {
                Process.Start(new ProcessStartInfo { FileName = browser, Arguments = $"--app={url} --window-size=1480,920", UseShellExecute = false });
            }
            else
            {
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Could not auto-open browser ({ex.Message}). Open manually: {url}");
        }
    }

    private static byte[]? LoadEmbeddedHtmlBytes()
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("MW5ModScanner.mw5_decoder.html");
            if (stream == null) return null;
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return ms.ToArray();
        }
        catch { return null; }
    }

    private static string? FindDecoderHtmlPath()
    {
        string baseDir = AppContext.BaseDirectory;
        string[] checks =
        {
            Path.Combine(baseDir, "mw5_decoder.html"),
            Path.Combine(Directory.GetCurrentDirectory(), "mw5_decoder.html"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "mw5_decoder.html"))
        };
        return checks.FirstOrDefault(File.Exists);
    }

    private static string GetCatalogPath() => Path.Combine(AppContext.BaseDirectory, "mw5_catalog.json");
    private static string GetAuditPath() => Path.Combine(AppContext.BaseDirectory, "mw5_sample_for_audit.json");

    private static void HandleRequest(HttpListenerContext ctx, string? uiPath, byte[]? embeddedHtml)
    {
        string path = (ctx.Request.Url?.AbsolutePath ?? "/").TrimEnd('/');
        if (string.IsNullOrEmpty(path)) path = "/";
        string method = ctx.Request.HttpMethod.ToUpperInvariant();

        try
        {
            // Issue/bug is: writes must originate from this local user interface.
            // Solution is: check host and same-origin JSON for save mutations before parsing input.
            if (method == "POST" && (path.StartsWith("/api/save/") || path.StartsWith("/api/engine-ini/") || path.StartsWith("/api/mods/modlist/")))
            {
                var origin = ctx.Request.Headers["Origin"];
                var local = "http://127.0.0.1:" + ctx.Request.LocalEndPoint!.Port;
                if (!string.Equals(ctx.Request.Url?.GetLeftPart(UriPartial.Authority),local,StringComparison.OrdinalIgnoreCase)
                    || (origin != null && !string.Equals(origin,local,StringComparison.OrdinalIgnoreCase))
                    || !string.Equals(ctx.Request.ContentType?.Split(';')[0].Trim(),"application/json",StringComparison.OrdinalIgnoreCase))
                { WriteJson(ctx.Response,403,new { error = "Use the Bay9 window for save operations." }); return; }
            }
            if (method == "GET" && path == "/api/ping")
            {
                HasSeenClient = true;
                Interlocked.Exchange(ref LastHeartbeatTicks, DateTime.UtcNow.Ticks);
                WriteJson(ctx.Response, 200, new { ok = true });
                return;
            }
            if (method == "GET" && path == "/api/events")
            {
                // Issue/bug is: idle browser tabs stop firing JS heartbeats on time.
                // Solution is: hold an open SSE stream on /api/events to track active tabs.
                HasSeenClient = true;
                Interlocked.Increment(ref ActiveSseClients);
                try
                {
                    ctx.Response.StatusCode = 200;
                    ctx.Response.ContentType = "text/event-stream; charset=utf-8";
                    ctx.Response.Headers["Cache-Control"] = "no-cache";
                    ctx.Response.KeepAlive = true;
                    byte[] ka = Encoding.UTF8.GetBytes(": keepalive\n\n");
                    while (!ShutdownEvent.IsSet)
                    {
                        ctx.Response.OutputStream.Write(ka, 0, ka.Length);
                        ctx.Response.OutputStream.Flush();
                        Interlocked.Exchange(ref LastHeartbeatTicks, DateTime.UtcNow.Ticks);
                        for (int i = 0; i < 15 && !ShutdownEvent.IsSet; i++) Thread.Sleep(1000);
                    }
                }
                catch { }
                finally
                {
                    Interlocked.Decrement(ref ActiveSseClients);
                    try { ctx.Response.Close(); } catch { }
                }
                return;
            }
            if (method == "GET" && path == "/")
            {
                HasSeenClient = true;
                Interlocked.Exchange(ref LastHeartbeatTicks, DateTime.UtcNow.Ticks);
                byte[] htmlBytes = embeddedHtml ?? File.ReadAllBytes(uiPath!);
                WriteResponse(ctx.Response, 200, "text/html; charset=utf-8", htmlBytes);
                return;
            }
            if (method == "GET" && path == "/api/fonts")
            {
                var fonts = new List<string>();
                try
                {
                    using var ifc = new System.Drawing.Text.InstalledFontCollection();
                    fonts = ifc.Families
                        .Select(f => f.Name)
                        .Where(n => !string.IsNullOrWhiteSpace(n))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }
                catch { }
                WriteJson(ctx.Response, 200, new { fonts });
                return;
            }
            if (method == "GET" && path == "/api/platforms")
            {
                WriteJson(ctx.Response, 200, BuildPlatformInfo());
                return;
            }
            if (method == "GET" && path == "/api/catalog")
            {
                string catPath = GetCatalogPath();
                if (!File.Exists(catPath)) { WriteJson(ctx.Response, 404, new { error = "No cached mw5_catalog.json found yet." }); return; }
                WriteResponse(ctx.Response, 200, "application/json; charset=utf-8", File.ReadAllBytes(catPath));
                return;
            }
            if (method == "GET" && path == "/api/scan/status")
            {
                // Issue/bug is: /api/scan/status serialized, deserialized, and re-serialized CurrentScan on every poll tick.
                // Solution is: serialize CurrentScan once under ScanLock and write the JSON bytes directly.
                string snapJson;
                lock (ScanLock) { snapJson = JsonConvert.SerializeObject(CurrentScan); }
                WriteResponse(ctx.Response, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(snapJson));
                return;
            }
            if (method == "POST" && path == "/api/scan/check")
            {
                string body = ReadBody(ctx.Request);
                var req = JsonConvert.DeserializeObject<ScanRequest>(body) ?? new ScanRequest();
                WriteJson(ctx.Response, 200, CheckModPakDelta(req));
                return;
            }
            if (method == "POST" && path == "/api/browse")
            {
                var req = ParseJObjectOrEmpty(ReadBody(ctx.Request));
                var (picked, err) = OpenWindowsFolderDialog(req["title"]?.Value<string>() ?? "Select Folder", req["initialPath"]?.Value<string>() ?? "");
                WriteJson(ctx.Response, 200, new { path = picked ?? "", cancelled = string.IsNullOrWhiteSpace(picked), error = err ?? "" });
                return;
            }
            if (method == "POST" && path == "/api/browse-file")
            {
                var req = ParseJObjectOrEmpty(ReadBody(ctx.Request));
                string initDir = req["initialPath"]?.Value<string>() ?? "";
                if (string.IsNullOrWhiteSpace(initDir) || !Directory.Exists(initDir)) initDir = GetDefaultSaveGamesDir();
                var (picked, err) = OpenWindowsFileDialog(req["title"]?.Value<string>() ?? "Select MW5 Save File (.sav)", initDir, "MW5 Save Files (*.sav)|*.sav|All Files (*.*)|*.*");
                WriteJson(ctx.Response, 200, new { path = picked ?? "", cancelled = string.IsNullOrWhiteSpace(picked), error = err ?? "" });
                return;
            }
            if (method == "GET" && path == "/api/saves")
            {
                WriteJson(ctx.Response, 200, ListRecentSaves());
                return;
            }
            // Issue/bug is: overlapping HTTP requests can mutate a save during a reload.
            // Solution is: serialize load, restore, cleanup and write handlers.
            lock (Mw5SaveService.SaveGate)
            {
            if (method == "POST" && path == "/api/save/load")
            {
                var req = ParseJObjectOrEmpty(ReadBody(ctx.Request));
                string sp = req["savePath"]?.Value<string>() ?? "";
                var loaded = Mw5SaveService.LoadSave(sp, req["refresh"]?.Value<bool>() == true);
                LiveOverlayService.NotifyLoadedSave(loaded);
                WriteJson(ctx.Response, 200, loaded);
                return;
            }
            if (method == "POST" && path == "/api/save/write")
            {
                var req = JsonConvert.DeserializeObject<SaveWriteRequest>(ReadBody(ctx.Request)) ?? throw new InvalidDataException("Invalid save write payload.");
                var r = Mw5SaveService.WriteSave(req);
                WriteJson(ctx.Response, 200, new { saved = true, revision = Mw5SaveService.LastRevision, backupWarning = Mw5SaveService.BackupWarning, backupPath = r.BackupPath, weaponCount = r.WeaponCount, equipmentCount = r.EquipmentCount, cbills = r.Cbills, factionsUpdated = r.FactionsUpdated });
                return;
            }
            if (method == "POST" && path == "/api/save/add-mech")
            {
                var req = JsonConvert.DeserializeObject<AddMechRequest>(ReadBody(ctx.Request)) ?? throw new InvalidDataException("Invalid add-mech payload.");
                // Issue/bug is: adding full Active Bay mechs bypasses YAML engine spawning and causes missing-engine errors.
                // Solution is: force stripped Cold Storage adds.
                req.Stripped = true;
                var bp = ExtractStockMechBlueprintFromPaks(req);
                var r = Mw5SaveService.AddStockMechToSave(req.SavePath, bp, preferActiveBay: false, revision: req.Revision);
                WriteJson(ctx.Response, 200, new
                {
                    added = true,
                    mechAssetId = req.MechAssetId,
                    backupWarning = Mw5SaveService.BackupWarning, backupPath = r.BackupPath,
                    location = r.Location
                });
                return;
            }
            if (method == "POST" && path == "/api/save/move-mech")
            {
                var req = JsonConvert.DeserializeObject<MoveMechRequest>(ReadBody(ctx.Request)) ?? throw new InvalidDataException("Invalid move-mech payload.");
                bool toActive = string.Equals(req.TargetMode, "active", StringComparison.OrdinalIgnoreCase);
                var r = Mw5SaveService.MoveMechBayInPlace(req.SavePath, req.GuidHex, toActive, revision: req.Revision);
                WriteJson(ctx.Response, 200, new { moved = true, backupWarning = Mw5SaveService.BackupWarning, backupPath = r.BackupPath, location = r.Location, baySlot = r.BaySlot });
                return;
            }
            if (method == "POST" && path == "/api/save/delete-mech")
            {
                var req = JsonConvert.DeserializeObject<DeleteMechRequest>(ReadBody(ctx.Request)) ?? throw new InvalidDataException("Invalid delete-mech payload.");
                var r = Mw5SaveService.DeleteMechFromSave(req.SavePath, req.GuidHex, revision: req.Revision);
                WriteJson(ctx.Response, 200, new { deleted = true, backupWarning = Mw5SaveService.BackupWarning, backupPath = r.BackupPath, removedAssetId = r.RemovedAssetId });
                return;
            }
            if (method == "POST" && path == "/api/save/backups")
            {
                var req = ParseJObjectOrEmpty(ReadBody(ctx.Request));
                var backups = Mw5SaveService.ListBackupsForSave(req["savePath"]?.Value<string>() ?? "");
                WriteJson(ctx.Response, 200, new { backups });
                return;
            }
            if (method == "POST" && path == "/api/save/restore-backup")
            {
                var req = ParseJObjectOrEmpty(ReadBody(ctx.Request));
                string safetyBak = Mw5SaveService.RestoreBackup(req["savePath"]?.Value<string>() ?? "", req["backupPath"]?.Value<string>() ?? "", req["revision"]?.Value<string>() ?? "");
                WriteJson(ctx.Response, 200, new { restored = true, safetyBackup = safetyBak });
                return;
            }
            if (method == "POST" && path == "/api/save/prune-backups")
            {
                var req = ParseJObjectOrEmpty(ReadBody(ctx.Request));
                int keep = req["keepLatest"]?.Value<int?>() ?? 3;
                bool deleteAll = req["deleteAll"]?.Value<bool?>() ?? false;
                string? specificPath = req["backupPath"]?.Value<string>();
                int deleted = Mw5SaveService.PruneOldBackups(req["savePath"]?.Value<string>() ?? "", keep, deleteAll, specificPath);
                WriteJson(ctx.Response, 200, new { deleted });
                return;
            }
            }
            if (method == "POST" && path == "/api/scan")
            {
                var req = JsonConvert.DeserializeObject<ScanRequest>(ReadBody(ctx.Request)) ?? new ScanRequest();
                lock (ScanLock)
                {
                    if (CurrentScan.Running) { WriteJson(ctx.Response, 409, new { error = "A scan is already running." }); return; }
                    CurrentScan = new ScanProgressState { Running = true, Done = false, Mode = req.Incremental ? "Delta" : "Full", Phase = "Discovering .pak archives...", Percent = 2.0 };
                }
                _ = Task.Run(() => ExecuteScanJob(req));
                WriteJson(ctx.Response, 202, new { started = true });
                return;
            }
            if (method == "GET" && path == "/api/engine-ini/status")
            {
                int modCount = GetDetectedModCount();
                var hw = EngineIniService.DetectHardware(modCount, forceRefresh: true);
                var audit = EngineIniService.AuditEngineIni(hw.EngineIniPath);
                var rec = EngineIniService.BuildRecommendedOptions(hw);
                var revision = EngineIniService.RevisionOf(hw.EngineIniPath);
                WriteJson(ctx.Response, 200, new { revision, hardware = hw, audit, recommendedOptions = rec });
                return;
            }
            if (method == "POST" && path == "/api/engine-ini/preview")
            {
                var req = JsonConvert.DeserializeObject<EngineIniOptions>(ReadBody(ctx.Request)) ?? new EngineIniOptions();
                var hw = EngineIniService.DetectHardware(GetDetectedModCount(), forceRefresh: false);
                var preview = EngineIniService.Preview(req,hw);
                WriteJson(ctx.Response,200,new { generatedText = preview.Text, revision = preview.Revision, engineIniPath = hw.EngineIniPath });
                return;
            }
            if (method == "POST" && path == "/api/engine-ini/apply")
            {
                var req = JsonConvert.DeserializeObject<EngineIniApplyRequest>(ReadBody(ctx.Request)) ?? new EngineIniApplyRequest();
                var hw = EngineIniService.DetectHardware(GetDetectedModCount());
                var result = EngineIniService.ApplyEngineIni(req.Content, hw.EngineIniPath, req.Revision);
                WriteJson(ctx.Response, 200, new { applied = true, revision = EngineIniService.RevisionOf(hw.EngineIniPath), path = result.Path, backupPath = result.BackupPath, backupCreated = result.BackupCreated });
                return;
            }
            if (method == "POST" && path == "/api/engine-ini/restore")
            {
                var hw = EngineIniService.DetectHardware(GetDetectedModCount());
                string restoredPath = EngineIniService.RestoreEngineIni(hw.EngineIniPath, ParseJObjectOrEmpty(ReadBody(ctx.Request))["Revision"]?.Value<string>() ?? "");
                WriteJson(ctx.Response, 200, new { restored = true, path = restoredPath });
                return;
            }
            if (method == "GET" && path == "/api/overlay/status")
            {
                WriteJson(ctx.Response, 200, LiveOverlayService.GetStatus());
                return;
            }
            if (method == "POST" && path == "/api/overlay/settings")
            {
                var body = ReadBody(ctx.Request);
                var req = JsonConvert.DeserializeObject<OverlaySettingsDto>(body) ?? new OverlaySettingsDto();
                WriteJson(ctx.Response, 200, LiveOverlayService.UpdateSettings(req));
                return;
            }
            if (method == "POST" && path == "/api/overlay/cycle")
            {
                WriteJson(ctx.Response, 200, LiveOverlayService.CycleMode());
                return;
            }
            // Issue/bug is: Bay9 v1.2.0 had no per-asset .pak conflict inspector, modlist.json hygiene editor, installed DLC detector, or passive commit-memory monitor.
            // Solution is: expose /api/mods/conflicts/scan, /api/mods/modlist/apply, /api/mods/modlist/restore, /api/dlcs/installed, and /api/perf/status endpoints.
            if (method == "POST" && path == "/api/mods/conflicts/scan")
            {
                var req = JsonConvert.DeserializeObject<ModConflictScanRequest>(ReadBody(ctx.Request)) ?? new ModConflictScanRequest();
                WriteJson(ctx.Response, 200, ModConflictService.Scan(req));
                return;
            }
            if (method == "POST" && path == "/api/mods/modlist/apply")
            {
                var req = JsonConvert.DeserializeObject<ModlistApplyRequest>(ReadBody(ctx.Request)) ?? new ModlistApplyRequest();
                WriteJson(ctx.Response, 200, ModConflictService.ApplyModlistAction(req));
                return;
            }
            if (method == "POST" && path == "/api/mods/modlist/restore")
            {
                var req = JsonConvert.DeserializeObject<ModConflictScanRequest>(ReadBody(ctx.Request)) ?? new ModConflictScanRequest();
                WriteJson(ctx.Response, 200, ModConflictService.RestoreBackup(req));
                return;
            }
            if (method == "POST" && path == "/api/dlcs/installed")
            {
                var req = JsonConvert.DeserializeObject<ModConflictScanRequest>(ReadBody(ctx.Request)) ?? new ModConflictScanRequest();
                WriteJson(ctx.Response, 200, ModConflictService.DetectInstalledDlcs(req.GameDir));
                return;
            }
            if (method == "GET" && path == "/api/perf/status")
            {
                WriteJson(ctx.Response, 200, PerfMonitorService.GetSnapshot());
                return;
            }
            if (method == "GET" && path == "/api/pilot/traits")
            {
                string gameDir = (ctx.Request.QueryString["gameDir"] ?? "").Trim();
                string modsDir = (ctx.Request.QueryString["modsDir"] ?? "").Trim();
                string extraModsDir = (ctx.Request.QueryString["extraModsDir"] ?? "").Trim();
                bool forceRefresh = string.Equals(ctx.Request.QueryString["refresh"], "1", StringComparison.OrdinalIgnoreCase);
                WriteJson(ctx.Response, 200, PilotMetadataService.ListTraitsAndQuirks(gameDir, modsDir, extraModsDir, forceRefresh));
                return;
            }
            if (method == "GET" && path == "/api/portrait/list")
            {
                string gameDir = (ctx.Request.QueryString["gameDir"] ?? "").Trim();
                string modsDir = (ctx.Request.QueryString["modsDir"] ?? "").Trim();
                string extraModsDir = (ctx.Request.QueryString["extraModsDir"] ?? "").Trim();
                bool forceRefresh = string.Equals(ctx.Request.QueryString["refresh"], "1", StringComparison.OrdinalIgnoreCase);
                WriteJson(ctx.Response, 200, PortraitThumbnailService.ListAvailablePortraits(gameDir, modsDir, extraModsDir, forceRefresh));
                return;
            }
            if (method == "GET" && path == "/api/portrait/thumb")
            {
                string id = (ctx.Request.QueryString["id"] ?? "").Trim();
                string sourceMod = (ctx.Request.QueryString["sourceMod"] ?? "").Trim();
                string texturePath = (ctx.Request.QueryString["texturePath"] ?? "").Trim();
                string assetPath = (ctx.Request.QueryString["assetPath"] ?? "").Trim();
                string gameDir = (ctx.Request.QueryString["gameDir"] ?? "").Trim();
                string modsDir = (ctx.Request.QueryString["modsDir"] ?? "").Trim();
                string extraModsDir = (ctx.Request.QueryString["extraModsDir"] ?? "").Trim();
                byte[]? png = PortraitThumbnailService.GetOrRenderPng(id, sourceMod, texturePath, assetPath, gameDir, modsDir, extraModsDir);
                if (png != null && png.Length > 0)
                {
                    WriteResponse(ctx.Response, 200, "image/png", png);
                }
                else
                {
                    ctx.Response.StatusCode = 204;
                    ctx.Response.Close();
                }
                return;
            }
            if (method == "POST" && path == "/api/shutdown")
            {
                WriteJson(ctx.Response, 200, new { closing = true });
                _ = Task.Run(async () => { await Task.Delay(250); ShutdownEvent.Set(); });
                return;
            }

            WriteJson(ctx.Response, 404, new { error = $"Unknown endpoint: {method} {path}" });
        }
        catch (Exception ex)
        {
            WriteJson(ctx.Response, 500, new { error = ex.Message });
        }
    }

    private static JObject ParseJObjectOrEmpty(string body) => string.IsNullOrWhiteSpace(body) ? new JObject() : JObject.Parse(body);

    private static List<(string Dir, string Label, SourceFingerprint Fingerprint)> DiscoverSourcesWithFingerprints(ScanRequest req)
    {
        string gameDir = NormalizeMw5Root((req.GameDir ?? "").Trim().Trim('"'));
        string modsDir = (req.ModsDir ?? "").Trim().Trim('"');
        string extraModsDir = (req.ExtraModsDir ?? "").Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(modsDir) && !string.IsNullOrWhiteSpace(gameDir)) modsDir = Path.Combine(gameDir, "Mods");

        var jobs = new List<(string Dir, string Label, SourceFingerprint Fingerprint)>();

        static SourceFingerprint? ComputeFingerprint(string dir, SearchOption opt)
        {
            var paks = Directory.EnumerateFiles(dir, "*.pak", opt).Select(f => new FileInfo(f)).ToList();
            if (paks.Count == 0) return null;
            return new SourceFingerprint
            {
                FileSet = Mw5SaveService.Digest(Encoding.UTF8.GetBytes(string.Join("\n", paks.OrderBy(f=>f.FullName,StringComparer.Ordinal)
                    .Select(f=>$"{f.FullName}|{f.Length}|{f.LastWriteTimeUtc.Ticks}")))),
                PakCount = paks.Count,
                TotalBytes = paks.Sum(fi => fi.Length),
                LatestWriteTicks = paks.Max(fi => fi.LastWriteTimeUtc.Ticks)
            };
        }

        if (req.IncludeBasePaks && !string.IsNullOrWhiteSpace(gameDir))
        {
            string paksDir = Path.Combine(gameDir, "Content", "Paks");
            if (Directory.Exists(paksDir))
            {
                var fp = ComputeFingerprint(paksDir, SearchOption.AllDirectories);
                if (fp != null) jobs.Add((paksDir, "BaseGame/DLC", fp));
            }
        }

        void AddModRoot(string root, string prefix)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return;
            var topFp = ComputeFingerprint(root, SearchOption.TopDirectoryOnly);
            if (topFp != null) jobs.Add((root, Path.GetFileName(root), topFp));

            foreach (string sub in Directory.GetDirectories(root).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            {
                var fp = ComputeFingerprint(sub, SearchOption.AllDirectories);
                if (fp != null)
                {
                    string name = string.IsNullOrEmpty(prefix) ? Path.GetFileName(sub) : $"{prefix}/{Path.GetFileName(sub)}";
                    jobs.Add((sub, name, fp));
                }
            }
        }

        AddModRoot(modsDir, "");
        if (!string.IsNullOrWhiteSpace(extraModsDir) && !extraModsDir.Equals(modsDir, StringComparison.OrdinalIgnoreCase))
        {
            AddModRoot(extraModsDir, "Workshop");
        }

        return jobs;
    }

    private static (Dictionary<string, SourceFingerprint> Fingerprints, List<CatalogEntry> Entries) LoadExistingCatalogState()
    {
        var fps = new Dictionary<string, SourceFingerprint>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<CatalogEntry>();
        string catPath = GetCatalogPath();
        if (!File.Exists(catPath)) return (fps, entries);

        try
        {
            var root = JObject.Parse(File.ReadAllText(catPath));
            if (root["sourceFingerprints"] is JObject fpObj)
            {
                foreach (var prop in fpObj.Properties())
                {
                    var fp = prop.Value.ToObject<SourceFingerprint>();
                    if (fp != null) fps[prop.Name] = fp;
                }
            }
            if (root["sourceEntries"] is JArray arr)
            {
                entries = arr.ToObject<List<CatalogEntry>>() ?? new List<CatalogEntry>();
            }
            else fps.Clear();
        }
        catch { fps.Clear(); entries.Clear(); }

        return (fps, entries);
    }

    private static object CheckModPakDelta(ScanRequest req)
    {
        var currentSources = DiscoverSourcesWithFingerprints(req);
        var (savedFps, _) = LoadExistingCatalogState();
        bool hasBaseline = savedFps.Count > 0;

        var added = new List<string>();
        var updated = new List<string>();
        var unchanged = new List<string>();
        var currentLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var src in currentSources)
        {
            currentLabels.Add(src.Label);
            if (!savedFps.TryGetValue(src.Label, out var prevFp))
            {
                added.Add(src.Label);
            }
            else if (!src.Fingerprint.Matches(prevFp))
            {
                updated.Add(src.Label);
            }
            else
            {
                unchanged.Add(src.Label);
            }
        }

        var removed = savedFps.Keys.Where(k => !currentLabels.Contains(k)).OrderBy(k => k).ToList();

        return new
        {
            hasBaseline,
            totalDiscovered = currentSources.Count,
            addedCount = added.Count,
            updatedCount = updated.Count,
            removedCount = removed.Count,
            unchangedCount = unchanged.Count,
            hasChanges = !hasBaseline || added.Count > 0 || updated.Count > 0 || removed.Count > 0,
            added,
            updated,
            removed
        };
    }

    private static void ExecuteScanJob(ScanRequest req)
    {
        try
        {
            var jobs = DiscoverSourcesWithFingerprints(req);
            if (jobs.Count == 0)
            {
                lock (ScanLock)
                {
                    CurrentScan.Running = false;
                    CurrentScan.Done = true;
                    CurrentScan.Phase = "No .pak files found";
                    CurrentScan.Error = "No .pak archives were found in the selected Game or Mods folders.";
                }
                return;
            }

            var catalog = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
            // Issue/bug is: caching only winners erased shadowed assets on removal or rescan.
            // Solution is: keep a per-source cache and replay the original full-scan order.
            var perSource = new Dictionary<string,Dictionary<string,CatalogEntry>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string,CatalogEntry> Bucket(string label)
            {
                if (!perSource.TryGetValue(label,out var b)) perSource[label] = b = new(StringComparer.OrdinalIgnoreCase);
                return b;
            }
            var rawKeysById = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var warnings = new List<string>();
            var newFingerprints = new Dictionary<string, SourceFingerprint>(StringComparer.OrdinalIgnoreCase);

            var jobsToScan = new List<(string Dir, string Label, SourceFingerprint Fingerprint)>();
            int skipped = 0;

            if (req.Incremental)
            {
                var (savedFps, savedEntries) = LoadExistingCatalogState();
                var currentLabels = new HashSet<string>(jobs.Select(j => j.Label), StringComparer.OrdinalIgnoreCase);
                var unchangedLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var job in jobs)
                {
                    newFingerprints[job.Label] = job.Fingerprint;
                    if (savedFps.TryGetValue(job.Label, out var prevFp) && job.Fingerprint.Matches(prevFp))
                    {
                        unchangedLabels.Add(job.Label);
                        skipped++;
                    }
                    else
                    {
                        jobsToScan.Add(job);
                    }
                }

                // Keep cached entries for unchanged mods and drop removed or modified ones
                foreach (var e in savedEntries)
                {
                    if (unchangedLabels.Contains(e.SourceMod) && currentLabels.Contains(e.SourceMod))
                    {
                        Bucket(e.SourceMod)[$"{e.Category}:{e.ItemId}"] = e;
                    }
                }
            }
            else
            {
                foreach (var job in jobs) newFingerprints[job.Label] = job.Fingerprint;
                jobsToScan = jobs;
            }

            // Issue/bug is: Base Game and large mods took most of the scan duration while counting as 1 equal source with zero inner progress callbacks, freezing the bar until completion.
            // Solution is: weight each source by Sqrt(MB) and push throttled live updates (CurrentPak, asset counts, ItemsFound, Percent) from inside ScanDirectory.
            var jobWeights = jobsToScan.Select(j => Math.Max(1.0, Math.Sqrt(Math.Max(1.0, j.Fingerprint.TotalBytes / (1024.0 * 1024.0))))).ToList();
            double totalWeight = Math.Max(1.0, jobWeights.Sum());
            int totalPaks = jobsToScan.Sum(j => Math.Max(1, j.Fingerprint.PakCount));

            lock (ScanLock)
            {
                CurrentScan.TotalSources = jobsToScan.Count;
                CurrentScan.TotalPaks = totalPaks;
                CurrentScan.ScannedPaks = 0;
                CurrentScan.SkippedUnchanged = skipped;
                CurrentScan.ItemsFound = catalog.Count;
                CurrentScan.Percent = jobsToScan.Count == 0 ? 96.0 : 3.0;
                CurrentScan.Phase = req.Incremental
                    ? (jobsToScan.Count == 0 ? "All mods up to date (0 changed)" : $"Delta scanning {jobsToScan.Count} new/updated mod(s)...")
                    : $"Scanning {totalPaks} .pak archive(s) across {jobsToScan.Count} source(s)...";
            }

            int completed = 0;
            int scannedPaks = 0;
            double completedWeight = 0.0;
            for (int ji = 0; ji < jobsToScan.Count; ji++)
            {
                var job = jobsToScan[ji];
                double thisWeight = jobWeights[ji];
                int jobPakCount = Math.Max(1, job.Fingerprint.PakCount);
                string firstPak = "";
                try
                {
                    firstPak = Directory.EnumerateFiles(job.Dir, "*.pak", SearchOption.AllDirectories)
                        .Select(Path.GetFileName)
                        .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "";
                }
                catch { }

                lock (ScanLock)
                {
                    CurrentScan.CurrentSource = job.Label;
                    CurrentScan.CurrentPak = firstPak;
                    CurrentScan.CompletedSources = completed;
                    CurrentScan.ScannedPaks = scannedPaks;
                    CurrentScan.CurrentSourceAssetsDone = 0;
                    CurrentScan.CurrentSourceAssetsTotal = 0;
                    CurrentScan.Phase = $"Mounting {job.Label}...";
                    CurrentScan.Percent = Math.Round(3.0 + (completedWeight / totalWeight) * 93.0, 1);
                }

                int oldWarnings = warnings.Count;
                ScanDirectory(job.Dir, job.Label, Bucket(job.Label), rawKeysById, warnings, (activePak, assetsDone, assetsTotal, itemsCount) =>
                {
                    double frac = assetsTotal > 0 ? Math.Clamp((double)assetsDone / assetsTotal, 0.0, 1.0) : 0.05;
                    double pct = 3.0 + ((completedWeight + thisWeight * frac) / totalWeight) * 93.0;
                    lock (ScanLock)
                    {
                        CurrentScan.Phase = $"Scanning {job.Label}...";
                        if (!string.IsNullOrWhiteSpace(activePak)) CurrentScan.CurrentPak = activePak;
                        CurrentScan.CurrentSourceAssetsDone = assetsDone;
                        CurrentScan.CurrentSourceAssetsTotal = assetsTotal;
                        CurrentScan.ItemsFound = itemsCount;
                        CurrentScan.Percent = Math.Round(Math.Clamp(pct, 3.0, 96.0), 1);
                    }
                });

                if (oldWarnings != warnings.Count) newFingerprints.Remove(job.Label);
                completed++;
                scannedPaks += jobPakCount;
                completedWeight += thisWeight;

                foreach (var pair in Bucket(job.Label)) catalog[pair.Key] = pair.Value;
                lock (ScanLock)
                {
                    CurrentScan.CompletedSources = completed;
                    CurrentScan.ScannedPaks = Math.Min(totalPaks, scannedPaks);
                    CurrentScan.ItemsFound = catalog.Count;
                    CurrentScan.WarningCount = warnings.Count;
                    CurrentScan.Percent = Math.Round(3.0 + (completedWeight / totalWeight) * 93.0, 1);
                }
            }

            lock (ScanLock)
            {
                CurrentScan.Phase = "Writing mw5_catalog.json...";
                CurrentScan.CurrentPak = "";
                CurrentScan.Percent = 98.0;
            }

            catalog.Clear();
            foreach (var job in jobs)
                foreach (var pair in Bucket(job.Label)) catalog[pair.Key] = pair.Value;
            var sortedEntries = catalog.Values
                .OrderBy(e => e.Category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.ItemId, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var countsByCategory = sortedEntries.GroupBy(e => e.Category).ToDictionary(g => g.Key, g => g.Count());
            var countsByMod = sortedEntries.GroupBy(e => e.SourceMod).OrderByDescending(g => g.Count()).ToDictionary(g => g.Key, g => g.Count());

            string gameDir = NormalizeMw5Root((req.GameDir ?? "").Trim().Trim('"'));
            string modsDir = (req.ModsDir ?? "").Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(modsDir) && !string.IsNullOrWhiteSpace(gameDir)) modsDir = Path.Combine(gameDir, "Mods");

            var fullOutput = new
            {
                generatedAtUtc = DateTime.UtcNow.ToString("o"),
                platform = req.Platform,
                mw5Root = gameDir,
                modsDir,
                scanScope = req.IncludeBasePaks ? "BaseAndMods" : "ModsOnly",
                lastScanMode = req.Incremental ? "Delta" : "Full",
                totalEntries = sortedEntries.Count,
                countsByCategory,
                countsByMod,
                sourceEntries = perSource.Values.SelectMany(b=>b.Values),
                sourceFingerprints = newFingerprints,
                warnings,
                entries = sortedEntries
            };

            Mw5SaveService.StageReplace(GetCatalogPath(),Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(fullOutput, Formatting.Indented)),null);

            var sampleEntries = BuildAuditSamples(sortedEntries, rawKeysById);
            var auditOutput = new
            {
                generatedAtUtc = DateTime.UtcNow.ToString("o"),
                totalEntries = sortedEntries.Count,
                scannedSourceCount = jobsToScan.Count,
                skippedUnchangedCount = skipped,
                countsByCategory,
                topSourceMods = countsByMod.Take(25).ToDictionary(kv => kv.Key, kv => kv.Value),
                warningCount = warnings.Count,
                warnings = warnings.Take(20).ToList(),
                samples = sampleEntries
            };
            File.WriteAllText(GetAuditPath(), JsonConvert.SerializeObject(auditOutput, Formatting.Indented));

            lock (ScanLock)
            {
                CurrentScan.Running = false;
                CurrentScan.Done = true;
                CurrentScan.Phase = "Complete";
                CurrentScan.CurrentSource = "";
                CurrentScan.CurrentPak = "";
                CurrentScan.CompletedSources = jobsToScan.Count;
                CurrentScan.ScannedPaks = CurrentScan.TotalPaks;
                CurrentScan.Percent = 100.0;
                CurrentScan.ItemsFound = sortedEntries.Count;
                CurrentScan.WarningCount = warnings.Count;
                CurrentScan.CountsByCategory = countsByCategory;
            }
        }
        catch (Exception ex)
        {
            lock (ScanLock)
            {
                CurrentScan.Running = false;
                CurrentScan.Done = true;
                CurrentScan.Phase = "Error";
                CurrentScan.Error = ex.Message;
            }
        }
    }

    private static string GetDefaultSaveGamesDir()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string dir = Path.Combine(local, "MW5Mercs", "Saved", "SaveGames");
        return Directory.Exists(dir) ? dir : local;
    }

    private static object ListRecentSaves()
    {
        // Issue/bug is: recent saves dropdown listed raw hex filenames plus 0 KB contacts/metadata system saves from SaveGames root.
        // Solution is: filter out non-campaign system saves and read Campaign.json in each save folder to display real in-game company and save names.
        string root = GetDefaultSaveGamesDir();
        var list = new List<object>();
        if (Directory.Exists(root))
        {
            string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var campaignMetaCache = new Dictionary<string, (string Company, Dictionary<string, string> SaveNames)>(StringComparer.OrdinalIgnoreCase);

            (string Company, Dictionary<string, string> SaveNames) GetCampaignMeta(string dir)
            {
                if (campaignMetaCache.TryGetValue(dir, out var cached)) return cached;
                string company = "";
                var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    string? cj = Directory.GetFiles(dir, "Campaign.json", SearchOption.TopDirectoryOnly).FirstOrDefault();
                    if (!string.IsNullOrWhiteSpace(cj) && File.Exists(cj))
                    {
                        var jobj = JObject.Parse(File.ReadAllText(cj, Encoding.UTF8));
                        company = (jobj["Name"]?.Value<string>() ?? "").Trim();
                        if (jobj["Saves"] is JArray arr)
                        {
                            foreach (var tok in arr)
                            {
                                if (tok is not JObject so) continue;
                                string sfn = (so["SaveFileName"]?.Value<string>() ?? "").Trim();
                                string sn = (so["Name"]?.Value<string>() ?? "").Trim();
                                if (!string.IsNullOrWhiteSpace(sfn) && !string.IsNullOrWhiteSpace(sn))
                                    names[sfn] = sn;
                            }
                        }
                    }
                }
                catch { }
                var entry = (company, names);
                campaignMetaCache[dir] = entry;
                return entry;
            }

            var files = Directory.EnumerateFiles(root, "*.sav", SearchOption.AllDirectories)
                .Where(f =>
                {
                    string name = Path.GetFileName(f);
                    if (name.Contains(".bak_", StringComparison.OrdinalIgnoreCase)) return false;
                    if (name.EndsWith("_Backup.sav", StringComparison.OrdinalIgnoreCase)) return false;
                    if (name.StartsWith("blocked_contacts_", StringComparison.OrdinalIgnoreCase)) return false;
                    if (name.StartsWith("saved_contacts_", StringComparison.OrdinalIgnoreCase)) return false;
                    if (name.Equals("UserSaveMetaData.sav", StringComparison.OrdinalIgnoreCase)) return false;
                    return true;
                })
                .Select(f => new FileInfo(f))
                .Where(fi =>
                {
                    if (fi.Length < 10240)
                    {
                        string? d = fi.DirectoryName;
                        if (string.IsNullOrWhiteSpace(d)) return false;
                        string normDir = Path.GetFullPath(d).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                        if (normDir.Equals(fullRoot, StringComparison.OrdinalIgnoreCase)) return false;
                    }
                    return true;
                })
                .OrderByDescending(fi => fi.LastWriteTimeUtc)
                .Take(40);

            foreach (var fi in files)
            {
                string dir = fi.DirectoryName ?? "";
                string stem = Path.GetFileNameWithoutExtension(fi.Name);
                var (company, saveNames) = string.IsNullOrWhiteSpace(dir) ? ("", new Dictionary<string, string>()) : GetCampaignMeta(dir);
                saveNames.TryGetValue(stem, out string? inGameName);
                string displayName = "";
                if (!string.IsNullOrWhiteSpace(inGameName))
                    displayName = !string.IsNullOrWhiteSpace(company) ? $"{company} - {inGameName}" : inGameName;
                else if (!string.IsNullOrWhiteSpace(company))
                    displayName = $"{company} - {fi.Name}";

                list.Add(new
                {
                    path = fi.FullName,
                    fileName = fi.Name,
                    folder = fi.Directory?.Name ?? "",
                    companyName = company,
                    inGameName = inGameName ?? "",
                    displayName,
                    sizeKb = Math.Round(fi.Length / 1024.0, 1),
                    modified = fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm")
                });
            }
        }
        return new { saveRoot = root, saves = list };
    }

    private static object BuildPlatformInfo()
    {
        static string FirstExisting(params string[] paths) => paths.FirstOrDefault(Directory.Exists) ?? paths[0];
        string steamRoot = FirstExisting(@"C:\Program Files (x86)\Steam\steamapps\common\MechWarrior 5 Mercenaries\MW5Mercs", @"D:\SteamLibrary\steamapps\common\MechWarrior 5 Mercenaries\MW5Mercs", @"E:\SteamLibrary\steamapps\common\MechWarrior 5 Mercenaries\MW5Mercs");
        string steamWorkshop = FirstExisting(@"C:\Program Files (x86)\Steam\steamapps\workshop\content\784080", @"D:\SteamLibrary\steamapps\workshop\content\784080", @"E:\SteamLibrary\steamapps\workshop\content\784080");
        string epicRoot = FirstExisting(@"C:\Program Files\Epic Games\MW5Mercs\MW5Mercs", @"D:\Epic Games\MW5Mercs\MW5Mercs");
        string gogRoot = FirstExisting(@"C:\GOG Games\MechWarrior 5 Mercenaries\MW5Mercs", @"D:\GOG Games\MechWarrior 5 Mercenaries\MW5Mercs");
        string xboxRoot = FirstExisting(@"C:\XboxGames\MechWarrior 5- Mercenaries\Content\MW5Mercs", @"D:\XboxGames\MechWarrior 5- Mercenaries\Content\MW5Mercs");

        var platforms = new[]
        {
            new { id = "Steam", label = "Steam", gameDir = steamRoot, modsDir = Path.Combine(steamRoot, "Mods"), extraModsDir = Directory.Exists(steamWorkshop) ? steamWorkshop : "", detected = Directory.Exists(steamRoot) },
            new { id = "Epic", label = "Epic Games", gameDir = epicRoot, modsDir = Path.Combine(epicRoot, "Mods"), extraModsDir = "", detected = Directory.Exists(epicRoot) },
            new { id = "GOG", label = "GOG Galaxy", gameDir = gogRoot, modsDir = Path.Combine(gogRoot, "Mods"), extraModsDir = "", detected = Directory.Exists(gogRoot) },
            new { id = "Xbox", label = "Xbox / Game Pass", gameDir = xboxRoot, modsDir = Path.Combine(xboxRoot, "Mods"), extraModsDir = "", detected = Directory.Exists(xboxRoot) },
            new { id = "Custom", label = "Custom / Manual", gameDir = "", modsDir = "", extraModsDir = "", detected = false }
        };

        string catPath = GetCatalogPath();
        bool hasCached = File.Exists(catPath);
        int cachedCount = 0;
        string cachedAt = "";
        if (hasCached)
        {
            try
            {
                using var sr = new StreamReader(catPath);
                char[] buf = new char[1200];
                int n = sr.Read(buf, 0, buf.Length);
                string head = new string(buf, 0, n);
                var mCount = Regex.Match(head, "\"totalEntries\"\\s*:\\s*(\\d+)");
                if (mCount.Success) cachedCount = int.Parse(mCount.Groups[1].Value);
                var mDate = Regex.Match(head, "\"generatedAtUtc\"\\s*:\\s*\"([^\"]+)\"");
                if (mDate.Success) cachedAt = mDate.Groups[1].Value;
            }
            catch { }
        }

        return new { appVersion = "Bay9 v1.3.0 (MW5 Mod Scanner + Native Save Editor)", hasCachedCatalog = hasCached, cachedCount, cachedAt, platforms };
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    private sealed class Win32WindowOwner : System.Windows.Forms.IWin32Window
    {
        public IntPtr Handle { get; }
        public Win32WindowOwner(IntPtr handle) => Handle = handle;
    }

    // Issue/bug is: Windows Foreground Lock Timeout ignores SetForegroundWindow from a background server process, so a hidden TopMost WinForms owner caused Browse dialogs to open behind the browser window.
    // Solution is: parent FolderBrowserDialog and OpenFileDialog directly to the active foreground browser window via GetForegroundWindow() so Windows always renders the dialog on top.
    private static void PreWarmFileDialogsAsync()
    {
        var t = new Thread(() =>
        {
            try
            {
                EnsureVisualStylesOnce();
                using var _ = new System.Windows.Forms.OpenFileDialog();
            }
            catch { }
        });
        t.IsBackground = true;
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    private static int _visualStylesInitialized = 0;

    private static void EnsureVisualStylesOnce()
    {
        // Issue/bug is: calling Application.EnableVisualStyles() on every Browse click can throw after the first WinForms handle is created.
        // Solution is: run EnableVisualStyles at most once per process.
        if (Interlocked.Exchange(ref _visualStylesInitialized, 1) == 0)
        {
            try { System.Windows.Forms.Application.EnableVisualStyles(); } catch { }
        }
    }

    private static (string? Path, string? Error) OpenWindowsFolderDialog(string title, string initialPath)
    {
        string? result = null;
        string? error = null;
        IntPtr fgHwnd = GetForegroundWindow();
        var t = new Thread(() =>
        {
            try
            {
                EnsureVisualStylesOnce();
                using var dlg = new System.Windows.Forms.FolderBrowserDialog
                {
                    Description = title,
                    UseDescriptionForTitle = true,
                    AutoUpgradeEnabled = true
                };
                if (!string.IsNullOrWhiteSpace(initialPath) && Directory.Exists(initialPath))
                {
                    dlg.InitialDirectory = initialPath;
                    dlg.SelectedPath = initialPath;
                }
                var dr = fgHwnd != IntPtr.Zero ? dlg.ShowDialog(new Win32WindowOwner(fgHwnd)) : dlg.ShowDialog();
                if (dr == System.Windows.Forms.DialogResult.OK)
                {
                    result = dlg.SelectedPath;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        return (result, error);
    }

    private static (string? Path, string? Error) OpenWindowsFileDialog(string title, string initialDir, string filter)
    {
        string? result = null;
        string? error = null;
        IntPtr fgHwnd = GetForegroundWindow();
        var t = new Thread(() =>
        {
            try
            {
                EnsureVisualStylesOnce();
                // Issue/bug is: first-time OpenFileDialog cold-starts WinForms shell COM and link dereferencing, causing noticeable lag on Browse .sav.
                // Solution is: pre-warm WinForms at startup and disable unnecessary link dereferencing and path validation delays on OpenFileDialog.
                using var dlg = new System.Windows.Forms.OpenFileDialog
                {
                    Title = title,
                    Filter = filter,
                    RestoreDirectory = false,
                    AutoUpgradeEnabled = true,
                    DereferenceLinks = false,
                    ValidateNames = false,
                    CheckFileExists = true
                };
                if (!string.IsNullOrWhiteSpace(initialDir) && Directory.Exists(initialDir))
                {
                    dlg.InitialDirectory = initialDir;
                }
                var dr = fgHwnd != IntPtr.Zero ? dlg.ShowDialog(new Win32WindowOwner(fgHwnd)) : dlg.ShowDialog();
                if (dr == System.Windows.Forms.DialogResult.OK)
                {
                    result = dlg.FileName;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        return (result, error);
    }

    private static int RunCli(string[] args)
    {
        bool modsOnly = args.Any(a => a.Equals("--mods-only", StringComparison.OrdinalIgnoreCase));
        bool incremental = args.Any(a => a.Equals("--delta", StringComparison.OrdinalIgnoreCase));
        string? inputRoot = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
        string mw5Root = NormalizeMw5Root((inputRoot ?? "").Trim().Trim('"'));
        // Issue/bug is: CLI usage string still referenced MW5ModScanner.exe.
        // Solution is: reference Bay9.exe.
        if (string.IsNullOrWhiteSpace(mw5Root) || !Directory.Exists(mw5Root)) { Console.WriteLine("Usage: Bay9.exe --cli \"C:\\...\\MW5Mercs\" [--mods-only] [--delta]"); return 1; }
        ExecuteScanJob(new ScanRequest { Platform = "CLI", GameDir = mw5Root, ModsDir = Path.Combine(mw5Root, "Mods"), IncludeBasePaks = !modsOnly, Incremental = incremental });
        Console.WriteLine($"Done: {CurrentScan.ItemsFound} items (skipped={CurrentScan.SkippedUnchanged}), warnings={CurrentScan.WarningCount}");
        return string.IsNullOrEmpty(CurrentScan.Error) ? 0 : 1;
    }

    private static string NormalizeMw5Root(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        string sub = Path.Combine(path, "MW5Mercs");
        return (Directory.Exists(sub) && (Directory.Exists(Path.Combine(sub, "Mods")) || Directory.Exists(Path.Combine(sub, "Content")))) ? sub : path;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, System.Reflection.PropertyInfo?> _vfsPropByType = new();
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, System.Reflection.PropertyInfo?> _vfsNamePropByType = new();

    private static string ResolvePakNameForGameFile(object? gameFile, string fallbackPak)
    {
        // Issue/bug is: caching a single PropertyInfo across heterogeneous GameFile/Vfs subtypes can throw TargetException when loose files mix with .pak VfsEntry objects.
        // Solution is: cache Vfs and Name PropertyInfo per runtime Type in ConcurrentDictionary for zero-exception lookup.
        if (gameFile == null) return fallbackPak;
        try
        {
            var gfType = gameFile.GetType();
            var vfsProp = _vfsPropByType.GetOrAdd(gfType, static t => t.GetProperty("Vfs"));
            var vfs = vfsProp?.GetValue(gameFile);
            if (vfs != null)
            {
                var vfsType = vfs.GetType();
                var nameProp = _vfsNamePropByType.GetOrAdd(vfsType, static t => t.GetProperty("Name"));
                if (nameProp?.GetValue(vfs) is string rawName && !string.IsNullOrWhiteSpace(rawName))
                {
                    return Path.GetFileName(rawName);
                }
            }
        }
        catch { }
        return fallbackPak;
    }

    private static void ScanDirectory(string directory, string sourceMod, Dictionary<string, CatalogEntry> catalog, Dictionary<string, List<string>> rawKeysById, List<string> warnings, Action<string, int, int, int>? onProgress = null)
    {
        Console.Write($"Scanning [{sourceMod}]... ");
        int addedOrUpdated = 0;
        int failures = 0;
        string fallbackPak = "";
        try
        {
            fallbackPak = Directory.EnumerateFiles(directory, "*.pak", SearchOption.AllDirectories)
                .Select(Path.GetFileName)
                .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "";
        }
        catch { }

        try
        {
            using var provider = new DefaultFileProvider(directory, SearchOption.AllDirectories, new VersionContainer(EGame.GAME_UE4_26), StringComparer.Ordinal);
            provider.Initialize();
            provider.SubmitKey(new FGuid(), new FAesKey(ZeroAesKey));
            try { provider.LoadLocalization(ELanguage.English); } catch { }

            var candidatePaths = provider.Files.Keys.Where(k => k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase)).Where(IsCandidateAssetPath).ToList();
            int totalCandidates = candidatePaths.Count;
            onProgress?.Invoke(fallbackPak, 0, totalCandidates, catalog.Count);
            var progSw = Stopwatch.StartNew();
            long lastReportMs = 0;
            int assetIdx = 0;
            foreach (string assetPath in candidatePaths)
            {
                assetIdx++;
                if (onProgress != null && (assetIdx == 1 || assetIdx == totalCandidates || assetIdx % 10 == 0 || (progSw.ElapsedMilliseconds - lastReportMs) >= 120))
                {
                    lastReportMs = progSw.ElapsedMilliseconds;
                    string activePak = provider.Files.TryGetValue(assetPath, out var gf) ? ResolvePakNameForGameFile(gf, fallbackPak) : fallbackPak;
                    onProgress(activePak, assetIdx, totalCandidates, catalog.Count);
                }
                try
                {
                    var pkg = provider.LoadPackage(assetPath);
                    foreach (var export in pkg.GetExports())
                    {
                        string exportType = export.ExportType ?? "";
                        string? category = ClassifyCategory(exportType, assetPath);
                        if (category == null) continue;

                        var root = JObject.Parse(JsonConvert.SerializeObject(export));
                        var props = root["Properties"] as JObject;
                        var propertyScopes = CollectPropertyScopes(props);
                        string itemId = !string.IsNullOrWhiteSpace(export.Name) ? export.Name : Path.GetFileNameWithoutExtension(assetPath);
                        if (string.IsNullOrWhiteSpace(itemId)) continue;

                        string displayName = ExtractFirstText(propertyScopes, DisplayNameKeys);
                        if (category == "Mechs" && string.IsNullOrWhiteSpace(displayName)) displayName = BuildMechDisplayName(propertyScopes);

                        var extractedStats = ExtractStats(propertyScopes);
                        if (extractedStats.TryGetValue("WeaponSize", out var ws) && ws.Contains("Invalid", StringComparison.OrdinalIgnoreCase)) continue;
                        if (extractedStats.TryGetValue("bMechEquippable", out var me) && me.Equals("False", StringComparison.OrdinalIgnoreCase)) continue;
                        if (category == "CantinaUpgrades" && itemId.StartsWith("MechroleTrait_", StringComparison.OrdinalIgnoreCase)) continue;
                        if (category == "PilotPortraits")
                        {
                            string texPath = ExtractPortraitTexturePath(props);
                            if (!string.IsNullOrWhiteSpace(texPath)) extractedStats["TexturePath"] = texPath;
                        }
                        var entry = new CatalogEntry { ItemId = itemId, Category = category, AssetType = exportType, DisplayName = displayName, Description = ExtractFirstText(propertyScopes, DescriptionKeys), SourceMod = sourceMod, AssetPath = assetPath, Stats = extractedStats };
                        string dedupeKey = $"{category}:{itemId}";
                        catalog[dedupeKey] = entry;
                        if (propertyScopes.Count > 0) rawKeysById[dedupeKey] = CollectDebugKeys(props);
                        addedOrUpdated++;
                    }
                }
                catch (Exception) { failures++; }
            }
            if (failures > 0) warnings.Add($"[{sourceMod}] {failures} assets failed to decode.");
            Console.WriteLine($"{addedOrUpdated} items");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"SKIPPED ({ex.GetType().Name})");
            warnings.Add($"[{sourceMod}] {ex.Message}");
        }
    }

    private static StockMechBlueprint ExtractStockMechBlueprintFromPaks(AddMechRequest req)
    {
        float ton = req.Tonnage > 0f ? req.Tonnage : 50f;
        // BattleTech-scaled fallback structure & armor if mod asset omits explicit fields
        float ctS = MathF.Round(Math.Max(12f, ton * 0.40f));
        float stS = MathF.Round(Math.Max(8f, ton * 0.28f));
        float armS = MathF.Round(Math.Max(6f, ton * 0.20f));
        float legS = MathF.Round(Math.Max(8f, ton * 0.28f));
        var bp = new StockMechBlueprint
        {
            MechAssetId = req.MechAssetId,
            Structure = new[] { 15f, ctS, stS, stS, armS, armS, legS, legS },
            Armor = new[] { 18f, ctS * 1.6f, stS * 1.5f, stS * 1.5f, armS * 1.5f, armS * 1.5f, legS * 1.5f, legS * 1.5f },
            RearArmor = new[] { MathF.Round(ctS * 0.45f), MathF.Round(stS * 0.4f), MathF.Round(stS * 0.4f) }
        };

        // Build ordered search directories: specific mod dir first (if found), then modsDir, extraModsDir, and game Paks
        var searchDirs = new List<string>();
        void AddDirIfValid(string? d)
        {
            if (!string.IsNullOrWhiteSpace(d) && Directory.Exists(d) && !searchDirs.Any(x => x.Equals(d, StringComparison.OrdinalIgnoreCase)))
                searchDirs.Add(d);
        }
        if (!string.IsNullOrWhiteSpace(req.ModsDir) && !string.IsNullOrWhiteSpace(req.SourceMod))
        {
            AddDirIfValid(Path.Combine(req.ModsDir, req.SourceMod));
        }
        if (!string.IsNullOrWhiteSpace(req.ExtraModsDir) && !string.IsNullOrWhiteSpace(req.SourceMod))
        {
            AddDirIfValid(Path.Combine(req.ExtraModsDir, req.SourceMod));
        }
        AddDirIfValid(req.ModsDir);
        AddDirIfValid(req.ExtraModsDir);
        if (!string.IsNullOrWhiteSpace(req.GameDir))
        {
            string normRoot = NormalizeMw5Root(req.GameDir);
            AddDirIfValid(Path.Combine(normRoot, "MW5Mercs", "Content", "Paks"));
            AddDirIfValid(Path.Combine(normRoot, "MW5Mercs", "Mods"));
        }

        string stem = req.MechAssetId;
        if (stem.EndsWith("_MDA", StringComparison.OrdinalIgnoreCase)) stem = stem[..^4];

        JObject? mdaProps = null;
        JObject? loadoutProps = null;
        string? loadoutRefName = null;

        foreach (string dir in searchDirs)
        {
            if (mdaProps != null && loadoutProps != null) break;
            try
            {
                using var provider = new DefaultFileProvider(dir, SearchOption.AllDirectories, new VersionContainer(EGame.GAME_UE4_26), StringComparer.Ordinal);
                provider.Initialize();
                provider.SubmitKey(new FGuid(), new FAesKey(ZeroAesKey));

                // 1. Find MechDataAsset if not loaded yet
                if (mdaProps == null)
                {
                    string? mdaKey = null;
                    if (!string.IsNullOrWhiteSpace(req.AssetPath))
                    {
                        mdaKey = provider.Files.Keys.FirstOrDefault(k => k.Equals(req.AssetPath, StringComparison.OrdinalIgnoreCase));
                    }
                    mdaKey ??= provider.Files.Keys.FirstOrDefault(k =>
                        k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) &&
                        Path.GetFileNameWithoutExtension(k).Equals(req.MechAssetId, StringComparison.OrdinalIgnoreCase));

                    if (mdaKey != null)
                    {
                        var pkg = provider.LoadPackage(mdaKey);
                        foreach (var exp in pkg.GetExports())
                        {
                            var root = JObject.Parse(JsonConvert.SerializeObject(exp));
                            if (root["Properties"] is JObject pObj)
                            {
                                mdaProps = pObj;
                                loadoutRefName = FindLoadoutAssetRef(pObj);
                                break;
                            }
                        }
                    }
                }

                // 2. Find MechLoadoutDataAsset (by explicit ref or matching stem *_MLDA / *_Loadout)
                if (loadoutProps == null)
                {
                    string? loadKey = null;
                    if (!string.IsNullOrWhiteSpace(loadoutRefName))
                    {
                        loadKey = provider.Files.Keys.FirstOrDefault(k =>
                            k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) &&
                            Path.GetFileNameWithoutExtension(k).Equals(loadoutRefName, StringComparison.OrdinalIgnoreCase));
                    }
                    loadKey ??= provider.Files.Keys.FirstOrDefault(k =>
                        k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) &&
                        (Path.GetFileNameWithoutExtension(k).Equals(stem + "_MLDA", StringComparison.OrdinalIgnoreCase) ||
                         Path.GetFileNameWithoutExtension(k).Equals(stem + "_Loadout", StringComparison.OrdinalIgnoreCase) ||
                         Path.GetFileNameWithoutExtension(k).Equals(stem + "_DefaultLoadout", StringComparison.OrdinalIgnoreCase) ||
                         Path.GetFileNameWithoutExtension(k).Equals(req.MechAssetId + "_Loadout", StringComparison.OrdinalIgnoreCase)));

                    if (loadKey != null)
                    {
                        var pkg = provider.LoadPackage(loadKey);
                        foreach (var exp in pkg.GetExports())
                        {
                            var root = JObject.Parse(JsonConvert.SerializeObject(exp));
                            if (root["Properties"] is JObject pObj)
                            {
                                loadoutProps = pObj;
                                break;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        if (mdaProps != null)
        {
            TryReadPartsHealth(mdaProps, new[] { "MaxStructure", "Structure", "BaseStructure", "CurrentStructure" }, bp.Structure);
            TryReadPartsHealth(mdaProps, new[] { "MaxArmor", "DefaultArmor", "InstalledArmor", "Armor" }, bp.Armor);
            TryReadRearArmor(mdaProps, new[] { "DefaultRearArmor", "InstalledRearArmor", "RearArmor" }, bp.RearArmor);
        }

        var sourceForLoadout = loadoutProps ?? mdaProps;
        if (sourceForLoadout != null)
        {
            bp.FoundLoadoutAsset = loadoutProps != null;
            TryReadPartsHealth(sourceForLoadout, new[] { "InstalledArmor", "Armor", "CurrentArmor" }, bp.Armor);
            TryReadRearArmor(sourceForLoadout, new[] { "InstalledRearArmor", "RearArmor", "CurrentRearArmor" }, bp.RearArmor);
            if (!req.Stripped)
            {
                ExtractStockWeapons(sourceForLoadout, bp.Weapons);
                ExtractStockEquipment(sourceForLoadout, bp.PartEquipment);
                if (bp.Weapons.Count > 0 || bp.PartEquipment.Count > 0) bp.FoundLoadoutAsset = true;
            }
        }

        return bp;
    }

    private static string? FindLoadoutAssetRef(JObject props)
    {
        foreach (string key in new[] { "DefaultLoadout", "StockLoadout", "MechLoadout", "Loadout", "DefaultMechLoadout", "LoadoutAssetId", "MechLoadoutAssetId" })
        {
            var tok = FindPropertyCaseInsensitive(props, key);
            if (tok == null) continue;
            string? id = ExtractPrimaryAssetName(tok);
            if (!string.IsNullOrWhiteSpace(id)) return id;
            if (tok is JObject o && o["ObjectPath"] is JValue ov)
            {
                string s = ov.ToString();
                int dot = s.LastIndexOf('.');
                if (dot > 0) s = s[..dot];
                int slash = s.LastIndexOf('/');
                if (slash >= 0) s = s[(slash + 1)..];
                if (!string.IsNullOrWhiteSpace(s)) return s;
            }
        }
        return null;
    }

    private static string? ExtractPrimaryAssetName(JToken? tok)
    {
        if (tok == null) return null;
        if (tok is JValue v && !string.IsNullOrWhiteSpace(v.ToString())) return v.ToString();
        if (tok is JObject o)
        {
            if (o["PrimaryAssetName"] is JValue pan && !string.IsNullOrWhiteSpace(pan.ToString()) && !pan.ToString().Equals("None", StringComparison.OrdinalIgnoreCase))
                return pan.ToString();
            if (o["ID"] is JObject idObj) return ExtractPrimaryAssetName(idObj);
            if (o["AssetPathName"] is JValue apn)
            {
                string s = apn.ToString();
                int dot = s.LastIndexOf('.');
                if (dot >= 0 && dot + 1 < s.Length) return s[(dot + 1)..];
            }
        }
        return null;
    }

    private static string? ExtractPrimaryAssetType(JToken? tok)
    {
        if (tok is JObject o)
        {
            if (o["PrimaryAssetType"] is JObject pat && pat["Name"] is JValue nv && !string.IsNullOrWhiteSpace(nv.ToString()))
                return nv.ToString();
            if (o["ID"] is JObject idObj) return ExtractPrimaryAssetType(idObj);
        }
        return null;
    }

    private static void TryReadPartsHealth(JObject root, string[] keys, float[] target)
    {
        foreach (string k in keys)
        {
            if (FindPropertyCaseInsensitive(root, k) is JObject obj)
            {
                string[] partNames = { "Head", "CenterTorso", "LeftTorso", "RightTorso", "LeftArm", "RightArm", "LeftLeg", "RightLeg" };
                bool any = false;
                for (int i = 0; i < 8; i++)
                {
                    var pv = FindPropertyCaseInsensitive(obj, partNames[i]);
                    if (pv != null && float.TryParse(pv.ToString(), out float fv) && fv > 0f)
                    {
                        target[i] = fv;
                        any = true;
                    }
                }
                if (any) return;
            }
        }
    }

    private static void TryReadRearArmor(JObject root, string[] keys, float[] target)
    {
        foreach (string k in keys)
        {
            if (FindPropertyCaseInsensitive(root, k) is JObject obj)
            {
                string[] partNames = { "CenterTorsoRear", "LeftTorsoRear", "RightTorsoRear" };
                bool any = false;
                for (int i = 0; i < 3; i++)
                {
                    var pv = FindPropertyCaseInsensitive(obj, partNames[i]);
                    if (pv != null && float.TryParse(pv.ToString(), out float fv) && fv >= 0f)
                    {
                        target[i] = fv;
                        any = true;
                    }
                }
                if (any) return;
            }
        }
    }

    private static void ExtractStockWeapons(JObject root, List<StockMechWeaponSlot> list)
    {
        JArray? arr = FindPropertyCaseInsensitive(root, "InstalledWeapons") as JArray
            ?? FindPropertyCaseInsensitive(root, "Weapons") as JArray
            ?? (FindPropertyCaseInsensitive(root, "Loadout") is JObject lo ? FindPropertyCaseInsensitive(lo, "InstalledWeapons") as JArray : null);
        if (arr == null) return;

        foreach (var item in arr.OfType<JObject>())
        {
            string slotId = FindPropertyCaseInsensitive(item, "HardpointSlotID")?.ToString() ?? "";
            var wData = FindPropertyCaseInsensitive(item, "WeaponData") ?? item;
            var wIdTok = (wData is JObject wdo) ? (FindPropertyCaseInsensitive(wdo, "WeaponId") ?? wdo) : wData;
            string? weaponId = ExtractPrimaryAssetName(wIdTok);
            string? assetType = ExtractPrimaryAssetType(wIdTok);
            if (string.IsNullOrWhiteSpace(slotId) || string.IsNullOrWhiteSpace(weaponId)) continue;
            list.Add(new StockMechWeaponSlot
            {
                HardpointSlotId = slotId,
                WeaponId = weaponId,
                AssetType = string.IsNullOrWhiteSpace(assetType) ? "MWProjectileWeaponDataAsset" : assetType
            });
        }
    }

    private static void ExtractStockEquipment(JObject root, List<StockMechPartEquip> list)
    {
        JToken? eqRoot = FindPropertyCaseInsensitive(root, "Equipment")
            ?? (FindPropertyCaseInsensitive(root, "Loadout") is JObject lo ? FindPropertyCaseInsensitive(lo, "Equipment") : null);
        JArray? partArr = (eqRoot is JObject eqObj ? FindPropertyCaseInsensitive(eqObj, "MechPartEquipment") as JArray : null)
            ?? FindPropertyCaseInsensitive(root, "MechPartEquipment") as JArray;
        if (partArr == null) return;

        foreach (var partObj in partArr.OfType<JObject>())
        {
            string partEnum = FindPropertyCaseInsensitive(partObj, "MechPart")?.ToString() ?? "";
            if (string.IsNullOrWhiteSpace(partEnum)) continue;
            if (!partEnum.Contains("::")) partEnum = "EMechParts::" + partEnum;

            var slotsArr = FindPropertyCaseInsensitive(partObj, "SlottedEquipment") as JArray;
            if (slotsArr == null || slotsArr.Count == 0) continue;

            var pe = new StockMechPartEquip { MechPartEnum = partEnum };
            foreach (var sObj in slotsArr.OfType<JObject>())
            {
                int slotId = int.TryParse(FindPropertyCaseInsensitive(sObj, "SlotId")?.ToString(), out int sid) ? sid : 0;
                var stTok = FindPropertyCaseInsensitive(sObj, "SlotTypeAssetId");
                string stName = ExtractPrimaryAssetName(stTok) ?? "General_SlotType";
                string stType = ExtractPrimaryAssetType(stTok) ?? "MWSlotTypeDataAsset";

                var edTok = FindPropertyCaseInsensitive(sObj, "EquipmentData") ?? sObj;
                var eqIdTok = (edTok is JObject edo) ? (FindPropertyCaseInsensitive(edo, "EquipmentId") ?? edo) : edTok;
                string? eqId = ExtractPrimaryAssetName(eqIdTok);
                string? eqType = ExtractPrimaryAssetType(eqIdTok);
                if (string.IsNullOrWhiteSpace(eqId)) continue;

                pe.SlottedEquipment.Add(new StockMechEquipSlot
                {
                    SlotId = slotId,
                    SlotTypeAssetType = stType,
                    SlotTypeName = stName,
                    EquipAssetType = string.IsNullOrWhiteSpace(eqType) ? "MWEquipmentDataAsset" : eqType,
                    EquipId = eqId
                });
            }
            if (pe.SlottedEquipment.Count > 0) list.Add(pe);
        }
    }

    private static List<JObject> CollectPropertyScopes(JObject? props)
    {
        var scopes = new List<JObject>();
        if (props == null) return scopes;
        scopes.Add(props);
        foreach (string container in NestedContainerKeys)
        {
            if (FindPropertyCaseInsensitive(props, container) is JObject nested)
            {
                scopes.Add(nested);
                foreach (var innerProp in nested.Properties())
                {
                    if (innerProp.Value is JObject deepObj && (innerProp.Name.Contains("Data", StringComparison.OrdinalIgnoreCase) || innerProp.Name.Contains("Stats", StringComparison.OrdinalIgnoreCase) || innerProp.Name.Contains("Chassis", StringComparison.OrdinalIgnoreCase)))
                    {
                        scopes.Add(deepObj);
                    }
                }
            }
        }
        return scopes;
    }

    private static List<string> CollectDebugKeys(JObject? props)
    {
        var keys = new List<string>();
        if (props == null) return keys;
        foreach (var p in props.Properties().Take(30))
        {
            keys.Add(p.Name);
            if (p.Value is JObject nested && NestedContainerKeys.Any(k => k.Equals(p.Name, StringComparison.OrdinalIgnoreCase)))
            {
                foreach (var np in nested.Properties().Take(30)) keys.Add($"{p.Name}.{np.Name}");
            }
        }
        return keys;
    }

    private static bool IsGenericJunkMechName(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return true;
        string t = s.Trim();
        return t.Equals("Variants", StringComparison.OrdinalIgnoreCase)
            || t.Equals("Variant", StringComparison.OrdinalIgnoreCase)
            || t.Equals("Mechs", StringComparison.OrdinalIgnoreCase)
            || t.Equals("Mech", StringComparison.OrdinalIgnoreCase)
            || t.Equals("None", StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildMechDisplayName(List<JObject> scopes)
    {
        string chassis = ExtractFirstText(scopes, new[] { "ChassisFullName", "ChassisName", "MechName", "Name", "Chassis" });
        string variant = ExtractFirstText(scopes, new[] { "VariantName", "Variant", "VariantId" });
        if (IsGenericJunkMechName(chassis)) chassis = "";
        if (IsGenericJunkMechName(variant)) variant = "";
        if (!string.IsNullOrWhiteSpace(chassis) && !string.IsNullOrWhiteSpace(variant) && !chassis.Contains(variant, StringComparison.OrdinalIgnoreCase)) return $"{chassis} ({variant})";
        return !string.IsNullOrWhiteSpace(chassis) ? chassis : variant;
    }

    private static bool IsCandidateAssetPath(string assetPath)
    {
        string lower = assetPath.ToLowerInvariant();
        foreach (string skip in SkipPathFragments) if (lower.Contains(skip, StringComparison.Ordinal)) return false;
        foreach (string hint in CandidatePathHints) if (lower.Contains(hint, StringComparison.Ordinal)) return true;
        return false;
    }

    private static string ExtractPortraitTexturePath(JObject? props)
    {
        if (props == null) return "";
        string best = "";
        int bestScore = -1;
        void Walk(JToken? tok, string parentKey, int depth)
        {
            if (tok == null || depth > 7) return;
            if (tok is JObject obj)
            {
                foreach (var prop in obj.Properties())
                {
                    string k = prop.Name;
                    if ((k.Equals("ObjectPath", StringComparison.OrdinalIgnoreCase) || k.Equals("AssetPathName", StringComparison.OrdinalIgnoreCase))
                        && prop.Value.Type == JTokenType.String)
                    {
                        string raw = (prop.Value.Value<string>() ?? "").Trim();
                        if (raw.StartsWith("/", StringComparison.Ordinal) && raw.Length > 2 && !raw.StartsWith("/Script/", StringComparison.OrdinalIgnoreCase))
                        {
                            int dot = raw.IndexOf('.');
                            string clean = dot > 0 ? raw[..dot] : raw;
                            if (!clean.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase)) clean += ".uasset";
                            int score = 1;
                            string pk = parentKey.ToLowerInvariant();
                            if (pk.Contains("large") || pk.Contains("portrait") || pk.Contains("main")) score += 4;
                            if (pk.Contains("texture") || pk.Contains("image") || pk.Contains("icon")) score += 2;
                            if (clean.Contains("portrait", StringComparison.OrdinalIgnoreCase)) score += 2;
                            if (score > bestScore) { bestScore = score; best = clean; }
                        }
                    }
                    else
                    {
                        Walk(prop.Value, k, depth + 1);
                    }
                }
            }
            else if (tok is JArray arr)
            {
                foreach (var item in arr) Walk(item, parentKey, depth + 1);
            }
        }
        Walk(props, "", 0);
        return best;
    }

    private static string? ClassifyCategory(string exportType, string assetPath)
    {
        string t = exportType.ToLowerInvariant(), p = assetPath.ToLowerInvariant();
        if (!t.Contains("dataasset", StringComparison.Ordinal) && !t.Contains("mw", StringComparison.Ordinal) && !p.EndsWith("_mda.uasset", StringComparison.Ordinal)) return null;
        if (t.Contains("ammo", StringComparison.Ordinal) || p.Contains("ammoequipment", StringComparison.Ordinal)) return "Ammo";
        if (t.Contains("weapon", StringComparison.Ordinal)) return "Weapons";
        if (t.Contains("mechtraitdataasset", StringComparison.Ordinal)) return "CantinaUpgrades";
        // Issue/bug is: MWPilotTraitDataAsset entries were skipped by ClassifyCategory, leaving the Pilot Traits selector without mod-scanned traits.
        // Solution is: index MWPilotTraitDataAsset assets under the PilotTraits category so vanilla, DLC7, PilotOverhaul, and Zatara traits populate the selector automatically.
        if (t.Contains("pilottraitdataasset", StringComparison.Ordinal)) return "PilotTraits";
        // Issue/bug is: MWPortraitAsset entries from vanilla and portrait pack mods were not indexed during .pak scans.
        // Solution is: classify MWPortraitAsset data assets under PilotPortraits so the visual Portrait Pack Picker discovers every installed pack automatically.
        if (t.Contains("portraitasset", StringComparison.Ordinal)) return "PilotPortraits";
        if (t.Contains("mechdataasset", StringComparison.Ordinal) || t.Contains("chassisdataasset", StringComparison.Ordinal) || p.EndsWith("_mda.uasset", StringComparison.Ordinal)) return "Mechs";
        if (t.Contains("equipment", StringComparison.Ordinal) || t.Contains("heatsink", StringComparison.Ordinal) || t.Contains("masc", StringComparison.Ordinal) || t.Contains("jumpjet", StringComparison.Ordinal) || t.Contains("ecm", StringComparison.Ordinal) || t.Contains("bap", StringComparison.Ordinal) || t.Contains("targetingcomputer", StringComparison.Ordinal) || t.Contains("structure", StringComparison.Ordinal) || t.Contains("armor", StringComparison.Ordinal) || t.Contains("engine", StringComparison.Ordinal) || t.Contains("gyro", StringComparison.Ordinal)) return "Equipment";
        return null;
    }

    private static string ExtractFirstText(List<JObject> scopes, string[] candidateKeys)
    {
        foreach (string key in candidateKeys)
            foreach (var scope in scopes)
            {
                string text = ExtractTextFromToken(FindPropertyCaseInsensitive(scope, key));
                if (!string.IsNullOrWhiteSpace(text)) return CleanText(text);
            }
        return "";
    }

    private static JToken? FindPropertyCaseInsensitive(JObject obj, string name)
    {
        foreach (var prop in obj.Properties()) if (prop.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return prop.Value;
        return null;
    }

    private static string ExtractTextFromToken(JToken? token)
    {
        if (token == null || token.Type == JTokenType.Null) return "";
        if (token.Type == JTokenType.String) return token.Value<string>() ?? "";
        if (token is JObject obj)
        {
            string? localized = obj["LocalizedString"]?.Value<string>(); if (!string.IsNullOrWhiteSpace(localized)) return localized;
            string? source = obj["SourceString"]?.Value<string>(); if (!string.IsNullOrWhiteSpace(source)) return source;
            string? cultureInvariant = obj["CultureInvariantString"]?.Value<string>(); if (!string.IsNullOrWhiteSpace(cultureInvariant)) return cultureInvariant;
        }
        return "";
    }

    private static Dictionary<string, string> ExtractStats(List<JObject> scopes)
    {
        var stats = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string key in StatKeys)
        {
            if (stats.ContainsKey(key)) continue;
            foreach (var scope in scopes)
            {
                JToken? token = FindPropertyCaseInsensitive(scope, key);
                if (token == null || token.Type == JTokenType.Null) continue;
                if (token.Type is JTokenType.Integer or JTokenType.Float or JTokenType.Boolean) { stats[key] = token.ToString(); break; }
                else if (token.Type == JTokenType.String) { string val = token.Value<string>() ?? ""; if (!string.IsNullOrWhiteSpace(val) && val.Length <= 80) { stats[key] = val; break; } }
                else if (token is JObject sub)
                {
                    string textVal = ExtractTextFromToken(sub);
                    if (!string.IsNullOrWhiteSpace(textVal) && textVal.Length <= 80) { stats[key] = CleanText(textVal); break; }
                    if (sub["ObjectName"] != null) { stats[key] = sub["ObjectName"]?.Value<string>() ?? ""; break; }
                }
            }
        }
        return stats;
    }

    private static string CleanText(string text) => Regex.Replace(text.Replace("\r\n", " ").Replace("\n", " "), @"\s+", " ").Trim();

    private static List<AuditSampleEntry> BuildAuditSamples(List<CatalogEntry> entries, Dictionary<string, List<string>> rawKeysById)
    {
        var samples = new List<AuditSampleEntry>();
        var usedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void TryAdd(CatalogEntry? e)
        {
            if (e == null) return;
            string k = $"{e.Category}:{e.ItemId}";
            if (!usedKeys.Add(k)) return;
            samples.Add(new AuditSampleEntry { Entry = e, RawPropertyKeys = rawKeysById.TryGetValue(k, out var keys) ? keys : new List<string>() });
        }
        foreach (string cat in new[] { "Weapons", "Ammo", "Equipment", "Mechs" })
        {
            var catItems = entries.Where(e => e.Category == cat).ToList();
            TryAdd(catItems.FirstOrDefault(e => !string.IsNullOrWhiteSpace(e.DisplayName) || !string.IsNullOrWhiteSpace(e.Description)) ?? catItems.FirstOrDefault());
            TryAdd(catItems.FirstOrDefault(e => e.SourceMod != "BaseGame/DLC"));
        }
        foreach (string modHint in new[] { "zatara", "zulu", "cheat", "atlas" })
        {
            TryAdd(entries.FirstOrDefault(e => e.SourceMod.Contains(modHint, StringComparison.OrdinalIgnoreCase) || e.ItemId.Contains(modHint, StringComparison.OrdinalIgnoreCase)));
        }
        return samples;
    }

    private static readonly object ModCountCacheLock = new();
    private static string _cachedModCountPath = "";
    private static DateTime _cachedModCountUtc = DateTime.MinValue;
    private static int _cachedModCountVal = 0;

    private static int GetDetectedModCount()
    {
        // Issue/bug is: re-parsing mw5_mod_catalog.json on every Engine.ini preview click caused noticeable latency on large mod catalogs.
        // Solution is: cache the counted mod total keyed by catalog file path and LastWriteTimeUtc so preview calls complete immediately.
        try
        {
            string catPath = GetCatalogPath();
            if (!File.Exists(catPath)) return 0;
            DateTime mtime = File.GetLastWriteTimeUtc(catPath);
            lock (ModCountCacheLock)
            {
                if (_cachedModCountPath.Equals(catPath, StringComparison.OrdinalIgnoreCase) && _cachedModCountUtc == mtime)
                {
                    return _cachedModCountVal;
                }
            }

            var (savedFps, savedEntries) = LoadExistingCatalogState();
            var mods = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var key in savedFps.Keys)
            {
                if (!string.IsNullOrWhiteSpace(key)
                    && !key.Equals("BaseGame/DLC", StringComparison.OrdinalIgnoreCase)
                    && !key.Equals("BaseGame", StringComparison.OrdinalIgnoreCase))
                {
                    mods.Add(key);
                }
            }
            if (mods.Count == 0)
            {
                foreach (var entry in savedEntries)
                {
                    string m = entry.SourceMod ?? "";
                    if (!string.IsNullOrWhiteSpace(m)
                        && !m.Equals("BaseGame/DLC", StringComparison.OrdinalIgnoreCase)
                        && !m.Equals("BaseGame", StringComparison.OrdinalIgnoreCase))
                    {
                        mods.Add(m);
                    }
                }
            }
            int count = mods.Count;
            lock (ModCountCacheLock)
            {
                _cachedModCountPath = catPath;
                _cachedModCountUtc = mtime;
                _cachedModCountVal = count;
            }
            return count;
        }
        catch { return 0; }
    }

    private static string ReadBody(HttpListenerRequest req)
    {
        // Issue/bug is: reading HttpListenerRequest.InputStream without a size cap allowed malformed or oversized requests to exhaust memory.
        // Solution is: reject payloads above a 25 MB safety ceiling before reading the stream.
        const long maxBytes = 25L * 1024L * 1024L;
        if (req.ContentLength64 > maxBytes) throw new InvalidOperationException("Request payload exceeds 25 MB safety limit.");
        using var sr = new StreamReader(req.InputStream, req.ContentEncoding ?? Encoding.UTF8);
        return sr.ReadToEnd();
    }
    private static void WriteJson(HttpListenerResponse res, int status, object payload) => WriteResponse(res, status, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(payload)));
    // Issue/bug is: WriteResponse omitted Cache-Control headers, allowing Edge/Chrome app windows to serve stale cached mw5_decoder.html after rebuilding Bay9.exe.
    // Solution is: attach no-store/no-cache headers to every local HTTP response so rebuilt UI assets always load fresh.
    private static void WriteResponse(HttpListenerResponse res, int status, string contentType, byte[] bytes)
    {
        res.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate, max-age=0";
        res.Headers["Pragma"] = "no-cache";
        res.StatusCode = status; res.ContentType = contentType; res.ContentLength64 = bytes.Length;
        res.OutputStream.Write(bytes, 0, bytes.Length); res.OutputStream.Close();
    }
}


internal sealed class HardwareProfileDto
{
    public string CpuName { get; set; } = "Unknown CPU";
    public int PhysicalCores { get; set; }
    public int LogicalCores { get; set; }
    public string GpuName { get; set; } = "Unknown GPU";
    public long GpuVramMb { get; set; }
    public long SystemRamMb { get; set; }
    public int InstalledModCount { get; set; }
    public string EngineIniPath { get; set; } = "";
    public bool EngineIniExists { get; set; }
    public bool BackupExists { get; set; }
    public string BackupPath { get; set; } = "";
    public bool Mw5Running { get; set; }
}

internal sealed class EngineIniFindingDto
{
    public string Severity { get; set; } = "info";
    public string Category { get; set; } = "";
    public int LineNumber { get; set; }
    public string LineText { get; set; } = "";
    public string Message { get; set; } = "";
}

internal sealed class EngineIniAuditDto
{
    public bool Exists { get; set; }
    public string Path { get; set; } = "";
    public int LineCount { get; set; }
    public int DeadUe5Count { get; set; }
    public int StutterTrapCount { get; set; }
    public int D3d12Count { get; set; }
    public bool LoggingDisabled { get; set; }
    public string CurrentContent { get; set; } = "";
    public List<EngineIniFindingDto> Findings { get; set; } = new();
}

internal sealed class EngineIniOptions
{
    public bool VsyncOff { get; set; } = true;
    public bool AllowTearing { get; set; } = true;
    public bool MotionBlurOff { get; set; } = true;
    public bool FilmGrainOff { get; set; } = true;
    public bool ChromaticAberrationOff { get; set; } = true;
    public double Sharpen { get; set; } = 1.5;
    public bool AudioCushion { get; set; } = false;
    public int PoolSizeMb { get; set; } = 4096;
    public int IoCacheMb { get; set; } = 128;
    public bool EnablePakCache { get; set; } = true;
}

internal sealed class EngineIniApplyRequest
{
    public string Revision { get; set; } = "";
    public string Content { get; set; } = "";
    public EngineIniOptions? Options { get; set; }
}

internal static class EngineIniService
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_LOGICAL_PROCESSOR_INFORMATION
    {
        public UIntPtr ProcessorMask;
        public uint Relationship;
        public ulong Data1;
        public ulong Data2;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetLogicalProcessorInformation(IntPtr buffer, ref uint returnLength);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DXGI_ADAPTER_DESC1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
        public uint VendorId;
        public uint DeviceId;
        public uint SubSysId;
        public uint Revision;
        public UIntPtr DedicatedVideoMemory;
        public UIntPtr DedicatedSystemMemory;
        public UIntPtr SharedSystemMemory;
        public long AdapterLuid;
        public uint Flags;
    }

    [DllImport("dxgi.dll")]
    private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr ppFactory);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate uint ComReleaseDelegate(IntPtr self);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int EnumAdapters1Delegate(IntPtr factory, uint index, out IntPtr adapter);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetDesc1Delegate(IntPtr adapter, out DXGI_ADAPTER_DESC1 desc);

    private static void ReleaseComPtr(IntPtr ptr)
    {
        if (ptr == IntPtr.Zero) return;
        IntPtr vtable = Marshal.ReadIntPtr(ptr);
        IntPtr fn = Marshal.ReadIntPtr(vtable, 2 * IntPtr.Size);
        var rel = Marshal.GetDelegateForFunctionPointer<ComReleaseDelegate>(fn);
        rel(ptr);
    }

    private static (string Name, long VramMb) DetectPrimaryGpuViaDxgi()
    {
        // Issue/bug is: WMI Win32_VideoController.AdapterRAM overflows at 4 GB on a 32-bit integer for modern high-VRAM GPUs.
        // Solution is: query DXGI IDXGIFactory1.EnumAdapters1 and IDXGIAdapter1.GetDesc1 directly for 64-bit DedicatedVideoMemory.
        IntPtr factory = IntPtr.Zero;
        try
        {
            var iidFactory1 = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
            int hr = CreateDXGIFactory1(ref iidFactory1, out factory);
            if (hr != 0 || factory == IntPtr.Zero) return ("Unknown GPU", 0);

            IntPtr fVtable = Marshal.ReadIntPtr(factory);
            var enumAdapters1 = Marshal.GetDelegateForFunctionPointer<EnumAdapters1Delegate>(Marshal.ReadIntPtr(fVtable, 12 * IntPtr.Size));

            string bestName = "Unknown GPU";
            ulong bestVram = 0;
            for (uint i = 0; i < 16; i++)
            {
                int ehr = enumAdapters1(factory, i, out IntPtr adapter);
                if (ehr != 0 || adapter == IntPtr.Zero) break;
                try
                {
                    IntPtr aVtable = Marshal.ReadIntPtr(adapter);
                    var getDesc1 = Marshal.GetDelegateForFunctionPointer<GetDesc1Delegate>(Marshal.ReadIntPtr(aVtable, 10 * IntPtr.Size));
                    if (getDesc1(adapter, out var desc) == 0)
                    {
                        bool isSoftware = (desc.Flags & 0x2u) != 0;
                        ulong vram = desc.DedicatedVideoMemory.ToUInt64();
                        if (!isSoftware && vram >= bestVram)
                        {
                            bestVram = vram;
                            bestName = (desc.Description ?? "Unknown GPU").Trim();
                        }
                    }
                }
                finally { ReleaseComPtr(adapter); }
            }
            return (bestName, (long)(bestVram / (1024UL * 1024UL)));
        }
        catch
        {
            return ("Unknown GPU", 0);
        }
        finally
        {
            ReleaseComPtr(factory);
        }
    }

    private static int DetectPhysicalCoreCount()
    {
        try
        {
            uint len = 0;
            GetLogicalProcessorInformation(IntPtr.Zero, ref len);
            if (len == 0) return Math.Max(1, Environment.ProcessorCount / 2);
            IntPtr buf = Marshal.AllocHGlobal((int)len);
            try
            {
                if (!GetLogicalProcessorInformation(buf, ref len)) return Math.Max(1, Environment.ProcessorCount / 2);
                int structSize = Marshal.SizeOf<SYSTEM_LOGICAL_PROCESSOR_INFORMATION>();
                int count = (int)len / structSize;
                int cores = 0;
                for (int i = 0; i < count; i++)
                {
                    var info = Marshal.PtrToStructure<SYSTEM_LOGICAL_PROCESSOR_INFORMATION>(IntPtr.Add(buf, i * structSize));
                    if (info.Relationship == 0) cores++;
                }
                return cores > 0 ? cores : Math.Max(1, Environment.ProcessorCount / 2);
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        catch { return Math.Max(1, Environment.ProcessorCount / 2); }
    }

    private static long DetectSystemRamMb()
    {
        try
        {
            var ms = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (GlobalMemoryStatusEx(ref ms)) return (long)(ms.ullTotalPhys / (1024UL * 1024UL));
        }
        catch { }
        return 0;
    }

    private static string DetectCpuName()
    {
        try
        {
            var val = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "") as string;
            if (!string.IsNullOrWhiteSpace(val)) return Regex.Replace(val.Trim(), @"\s+", " ");
        }
        catch { }
        return $"{Environment.ProcessorCount}-Thread CPU";
    }

    public static string GetDefaultEngineIniPath()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "MW5Mercs", "Saved", "Config", "WindowsNoEditor", "Engine.ini");
    }

    private static readonly object HwCacheLock = new();
    private static HardwareProfileDto? _cachedHw;

    public static HardwareProfileDto DetectHardware(int installedModCount, bool forceRefresh = false)
    {
        string iniPath = GetDefaultEngineIniPath();
        string bakPath = iniPath + ".bay9_backup";
        lock (HwCacheLock)
        {
            if (!forceRefresh && _cachedHw != null)
            {
                return new HardwareProfileDto
                {
                    CpuName = _cachedHw.CpuName,
                    PhysicalCores = _cachedHw.PhysicalCores,
                    LogicalCores = _cachedHw.LogicalCores,
                    GpuName = _cachedHw.GpuName,
                    GpuVramMb = _cachedHw.GpuVramMb,
                    SystemRamMb = _cachedHw.SystemRamMb,
                    InstalledModCount = installedModCount,
                    EngineIniPath = iniPath,
                    EngineIniExists = File.Exists(iniPath),
                    BackupExists = File.Exists(bakPath),
                    BackupPath = bakPath,
                    Mw5Running = Mw5SaveService.IsMw5Running()
                };
            }
        }
        var (gpuName, vramMb) = DetectPrimaryGpuViaDxgi();
        var fresh = new HardwareProfileDto
        {
            CpuName = DetectCpuName(),
            PhysicalCores = DetectPhysicalCoreCount(),
            LogicalCores = Environment.ProcessorCount,
            GpuName = gpuName,
            GpuVramMb = vramMb,
            SystemRamMb = DetectSystemRamMb(),
            InstalledModCount = installedModCount,
            EngineIniPath = iniPath,
            EngineIniExists = File.Exists(iniPath),
            BackupExists = File.Exists(bakPath),
            BackupPath = bakPath,
            Mw5Running = Mw5SaveService.IsMw5Running()
        };
        lock (HwCacheLock) { _cachedHw = fresh; }
        return fresh;
    }

    public static EngineIniOptions BuildRecommendedOptions(HardwareProfileDto hw)
    {
        int pool = hw.GpuVramMb >= 15000 ? 8192 : hw.GpuVramMb >= 10000 ? 6144 : hw.GpuVramMb >= 7500 ? 4096 : 3072;
        int ioCache = hw.SystemRamMb >= 24000 ? 256 : 128;
        return new EngineIniOptions
        {
            VsyncOff = true,
            AllowTearing = true,
            MotionBlurOff = true,
            FilmGrainOff = true,
            ChromaticAberrationOff = true,
            Sharpen = 1.5,
            AudioCushion = hw.PhysicalCores <= 4,
            PoolSizeMb = pool,
            IoCacheMb = ioCache,
            EnablePakCache = true
        };
    }

    private static readonly string[] Ue5OnlyPrefixes =
    {
        "r.nanite.", "r.lumen.", "r.lumenscene.", "r.megalights.", "r.shadow.virtual.",
        "r.tsr.", "r.rdg.", "r.io.directstorage.", "p.chaos.", "wp.runtime.",
        "r.fidelityfx.fsr2", "r.fidelityfx.fsr3", "r.fidelityfx.fsr4", "r.streamline.", "landscape.rendernanite"
    };

    public static EngineIniAuditDto AuditEngineIni(string path)
    {
        // Issue/bug is: exact string checks missed spaced assignments and 40 UE5-Only findings buried critical Stutter Traps at the bottom of the list.
        // Solution is: normalize whitespace around equals signs, cap UE5/DX12 samples separately with summary notes, sort findings by severity, and return current text for comparison.
        var dto = new EngineIniAuditDto { Path = path, Exists = File.Exists(path) };
        if (!dto.Exists) return dto;

        string fullText = File.ReadAllText(path);
        dto.CurrentContent = fullText.Length <= 65536 ? fullText : fullText[..65536] + "\r\n; ... truncated at 64 KB for display ...";
        string[] lines = fullText.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
        dto.LineCount = lines.Length;
        int ue5Sampled = 0;
        int d3d12Sampled = 0;

        for (int i = 0; i < lines.Length; i++)
        {
            string raw = lines[i].Trim();
            if (string.IsNullOrEmpty(raw) || raw.StartsWith(";") || raw.StartsWith("#") || raw.StartsWith("[")) continue;
            int semi = raw.IndexOf(';');
            string clean = (semi >= 0 ? raw[..semi] : raw).Trim();
            string norm = Regex.Replace(clean, @"\s*=\s*", "=");
            string low = norm.ToLowerInvariant();
            int ln = i + 1;

            if (Ue5OnlyPrefixes.Any(p => low.StartsWith(p)))
            {
                dto.DeadUe5Count++;
                if (ue5Sampled < 10)
                {
                    ue5Sampled++;
                    dto.Findings.Add(new EngineIniFindingDto { Severity = "warn", Category = "UE5-Only", LineNumber = ln, LineText = clean, Message = "Unreal Engine 5 setting ignored by MW5 (UE4.26)." });
                }
                continue;
            }
            if (low.StartsWith("d3d12.") || low.StartsWith("r.d3d12."))
            {
                dto.D3d12Count++;
                if (d3d12Sampled < 8)
                {
                    d3d12Sampled++;
                    dto.Findings.Add(new EngineIniFindingDto { Severity = "info", Category = "DX12-Only", LineNumber = ln, LineText = clean, Message = "Only applies under DX12; inactive if running DX11." });
                }
                continue;
            }
            if (IsSchedulingKey(low.Split('=')[0]))
            {
                dto.Findings.Add(new EngineIniFindingDto { Severity = "warn", Category = "Scheduling override", LineNumber = ln, LineText = clean,
                    Message = "Explicit override. Compare against the game defaults when investigating instability." });
            }
            else if (low == "r.gtsynctype=2")
            {
                dto.StutterTrapCount++;
                dto.Findings.Add(new EngineIniFindingDto { Severity = "error", Category = "Stutter Trap", LineNumber = ln, LineText = clean, Message = "Forces extra GameThread sync waits on CPU-bound systems." });
            }
            else if (low == "r.createshadersonload=1" || low == "niagara.createshadersonload=1")
            {
                dto.StutterTrapCount++;
                dto.Findings.Add(new EngineIniFindingDto { Severity = "error", Category = "Tab Lag", LineNumber = ln, LineText = clean, Message = "Blocks GameThread synchronously to compile shaders during tab and asset loads." });
            }
            else if (low == "r.renderthread.priority=2" || low == "r.rhithread.priority=2" || low == "s.asyncloadingthreadpriority=2")
            {
                dto.StutterTrapCount++;
                dto.Findings.Add(new EngineIniFindingDto { Severity = "warn", Category = "CPU Starvation", LineNumber = ln, LineText = clean, Message = "Elevated worker thread priority can starve GameThread on 4-core CPUs." });
            }
            else if (low == "r.streaming.usefixedpoolsize=0" || low == "r.texturestreaming.discardunusedmips=1")
            {
                dto.StutterTrapCount++;
                dto.Findings.Add(new EngineIniFindingDto { Severity = "warn", Category = "VRAM Thrash", LineNumber = ln, LineText = clean, Message = "Forces repeated CPU-to-GPU texture re-streaming instead of keeping textures in VRAM." });
            }
            else if (low == "r.streaming.poolsize=0")
            {
                dto.StutterTrapCount++;
                dto.Findings.Add(new EngineIniFindingDto { Severity = "warn", Category = "VRAM Risk", LineNumber = ln, LineText = clean, Message = "Setting PoolSize=0 removes VRAM streaming bounds and can trigger out-of-memory crashes on heavily modded saves." });
            }
            else if (low == "gc.creategcclusters=1" || low == "r.bforcegcafterlevelstreamedout=0" || low == "s.forcegcafterlevelstreamedout=1")
            {
                dto.StutterTrapCount++;
                dto.Findings.Add(new EngineIniFindingDto { Severity = "warn", Category = "GC Risk", LineNumber = ln, LineText = clean, Message = "Can cause mid-tab pauses or modded Blueprint instability in UE4.26." });
            }
            else if (low == "global=all off")
            {
                dto.LoggingDisabled = true;
                dto.Findings.Add(new EngineIniFindingDto { Severity = "info", Category = "Logging", LineNumber = ln, LineText = clean, Message = "Suppresses Unreal Engine log output." });
            }
        }

        if (dto.DeadUe5Count > ue5Sampled)
        {
            dto.Findings.Add(new EngineIniFindingDto
            {
                Severity = "warn",
                Category = "UE5-Only Summary",
                LineNumber = 0,
                LineText = $"{dto.DeadUe5Count - ue5Sampled} additional UE5-only lines omitted from sample list",
                Message = $"Total of {dto.DeadUe5Count} dead Unreal Engine 5 settings detected in this file."
            });
        }
        if (dto.D3d12Count > d3d12Sampled)
        {
            dto.Findings.Add(new EngineIniFindingDto
            {
                Severity = "info",
                Category = "DX12-Only Summary",
                LineNumber = 0,
                LineText = $"{dto.D3d12Count - d3d12Sampled} additional DX12-only lines omitted from sample list",
                Message = $"Total of {dto.D3d12Count} DX12-only settings detected in this file."
            });
        }

        int Rank(string s) => s switch { "error" => 0, "warn" => 1, _ => 2 };
        dto.Findings = dto.Findings.OrderBy(f => Rank(f.Severity)).ThenBy(f => f.LineNumber).ToList();
        return dto;
    }

    public static string GenerateEngineIni(EngineIniOptions opt, HardwareProfileDto hw)
    {
        int pool = Math.Clamp(opt.PoolSizeMb > 0 ? opt.PoolSizeMb : 4096, 1536, 12288);
        int ioCache = Math.Clamp(opt.IoCacheMb > 0 ? opt.IoCacheMb : 128, 64, 512);
        double sharpen = Math.Clamp(opt.Sharpen, 0.0, 3.0);

        var sb = new StringBuilder();
        sb.AppendLine("; Bay9 v1.3.0 Hardware-Tuned UE4.26 Engine.ini for MechWarrior 5: Mercenaries");
        sb.AppendLine($"; Detected Hardware: {hw.CpuName} ({hw.PhysicalCores}C/{hw.LogicalCores}T) | {hw.GpuName} ({hw.GpuVramMb} MB VRAM) | {hw.SystemRamMb} MB RAM");
        sb.AppendLine();
        sb.AppendLine("[/Script/Engine.Engine]");
        sb.AppendLine("bSmoothFrameRate=False");
        sb.AppendLine();
        if (opt.AudioCushion)
        {
            sb.AppendLine("[/Script/WindowsTargetPlatform.WindowsTargetSettings]");
            sb.AppendLine("AudioCallbackBufferFrameSize=2048");
            sb.AppendLine("AudioNumBuffersToEnqueue=3");
            sb.AppendLine();
        }
        // Issue/bug is: forcing asynchronous loading and parallel destruction changes game scheduling.
        // Solution is: leave these settings to the installed game and flag existing overrides separately.
        sb.AppendLine("[/Script/Engine.InputSettings]");
        sb.AppendLine("bEnableMouseSmoothing=False");
        sb.AppendLine("bViewAccelerationEnabled=False");
        sb.AppendLine();
        sb.AppendLine("[TextureStreaming]");
        sb.AppendLine("PoolSizeVRAMPercentage=70");
        sb.AppendLine();

        sb.AppendLine("[SystemSettings]");
        sb.AppendLine("; Display and Post-Processing");
        if (opt.VsyncOff) sb.AppendLine("r.VSync=0");
        if (opt.AllowTearing) sb.AppendLine("r.D3D11.UseAllowTearing=1");
        if (opt.FilmGrainOff)
        {
            sb.AppendLine("r.FilmGrain=0");
            sb.AppendLine("r.Tonemapper.GrainQuantization=1");
        }
        if (opt.ChromaticAberrationOff)
        {
            sb.AppendLine("r.SceneColorFringeQuality=0");
            sb.AppendLine("r.SceneColorFringe.Max=0");
        }
        sb.AppendLine("r.MaxAnisotropy=16");
        sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "r.Tonemapper.Sharpen={0:0.##}", sharpen));
        if (opt.MotionBlurOff) sb.AppendLine("r.MotionBlurQuality=0");
        sb.AppendLine();
        sb.AppendLine("; Anti-Aliasing (TAA)");
        sb.AppendLine("r.DefaultFeature.AntiAliasing=2");
        sb.AppendLine("r.PostProcessAAQuality=4");
        sb.AppendLine("r.TemporalAACurrentFrameWeight=0.2");
        sb.AppendLine("r.TemporalAASamples=8");
        sb.AppendLine("r.TemporalAACatmullRom=0");
        sb.AppendLine();
        sb.AppendLine("; Shader and package cache");
        sb.AppendLine("r.CreateShadersOnLoad=0");
        sb.AppendLine("niagara.CreateShadersOnLoad=0");
        sb.AppendLine("r.ShaderPipelineCache.Enabled=1");
        sb.AppendLine("r.ShaderPipelineCache.StartupMode=1");
        sb.AppendLine("pakcache.CachePerPakFile=" + (opt.EnablePakCache ? "1" : "0"));
        sb.AppendLine($"s.IoDispatcherCacheSizeMB={ioCache}");

        sb.AppendLine();
        sb.AppendLine("; Texture Streaming");
        sb.AppendLine("r.TextureStreaming=1");
        sb.AppendLine($"r.Streaming.PoolSize={pool}");
        sb.AppendLine("r.Streaming.UseFixedPoolSize=1");
        sb.AppendLine("r.Streaming.LimitPoolSizeToVRAM=1");
        sb.AppendLine("r.Streaming.DefragDynamicBounds=1");
        sb.AppendLine("r.Streaming.FramesForFullUpdate=5");
        sb.AppendLine("r.Streaming.MaxTempMemoryAllowed=512");
        sb.AppendLine("r.Streaming.AmortizeCPUToGPUCopy=1");
        sb.AppendLine();

        return sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n");
    }

    // Issue/bug is: a complete template dropped unrelated sections and could overwrite a newer file.
    // Solution is: replace only managed values in preview, bind Apply and Restore to the observed revision.
    private const string Begin = "; Bay9 managed settings BEGIN", End = "; Bay9 managed settings END";
    private static readonly object IniGate = new();
    private static bool IsSchedulingKey(string key) =>
        Regex.IsMatch(key,@"^(gc\.(AllowParallelGC|IncrementalBeginDestroyEnabled|MultithreadedDestructionEnabled|TimeBetweenPurgingPendingKillObjects)|s\.(AsyncLoading.*|ForceGCAfterLevelStreamedOut|LevelStreamingActorsUpdateTimeLimit|PriorityAsyncLoadingExtraTime|UnregisterComponentsTimeLimit)|r\.AllowAsyncRenderThreadUpdatesDuringGamethreadUpdates|a\.ParallelAnim.*|fx\.NiagaraParallel.*)$",RegexOptions.IgnoreCase);
    public static string RevisionOf(string path) => File.Exists(path) ? Mw5SaveService.Digest(File.ReadAllBytes(path)) : "missing";
    internal static string MergeIni(string existing,string profile)
    {
        string section = "";
        string Key(string line)
        {
            var t = line.Trim();
            if (t.StartsWith('[') && t.EndsWith(']')) section = t;
            int eq = t.IndexOf('=');
            return eq <= 0 || t.StartsWith(';') || t.StartsWith('#') ? "" : section + "|" + t[..eq].Trim();
        }
        var keys = profile.ReplaceLineEndings("\n").Split('\n').Select(Key).Where(x=>x.Length>0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        bool legacy = existing.TrimStart().StartsWith("; Bay9 v",StringComparison.Ordinal) && existing.Contains("Hardware-Tuned UE4.26 Engine.ini");
        // Issue/bug is: unchecking an option left its old value active after a second Apply.
        // Solution is: retire prior generated options only inside our block and retain custom section context.
        var optional = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "[SystemSettings]|r.VSync", "[SystemSettings]|r.D3D11.UseAllowTearing",
            "[SystemSettings]|r.FilmGrain", "[SystemSettings]|r.Tonemapper.GrainQuantization",
            "[SystemSettings]|r.SceneColorFringeQuality", "[SystemSettings]|r.SceneColorFringe.Max",
            "[SystemSettings]|r.MotionBlurQuality",
            "[/Script/WindowsTargetPlatform.WindowsTargetSettings]|AudioCallbackBufferFrameSize",
            "[/Script/WindowsTargetPlatform.WindowsTargetSettings]|AudioNumBuffersToEnqueue"
        };
        bool managed = false, found = false, emitSection = false;
        section = "";
        foreach (var line in existing.ReplaceLineEndings("\n").Split('\n'))
        {
            if (line.Trim()==Begin)
            {
                if (managed || found) throw new InvalidDataException("Duplicate Bay9 section.");
                managed = found = true; section = ""; continue;
            }
            if (line.Trim()==End)
            {
                if (!managed) throw new InvalidDataException("Broken Bay9 section.");
                managed = false; section=""; continue;
            }
            string key = Key(line);
            if (keys.Contains(key) || (managed && optional.Contains(key))) continue;
            if (key.Length>0 && (legacy || managed) && IsSchedulingKey(key[(key.LastIndexOf('|')+1)..])
                && (section.Equals("[SystemSettings]",StringComparison.OrdinalIgnoreCase)
                    || section.Equals("[/Script/Engine.GarbageCollectionSettings]",StringComparison.OrdinalIgnoreCase)
                    || section.Equals("[/Script/Engine.StreamingSettings]",StringComparison.OrdinalIgnoreCase))) continue;
            if (managed && (line.TrimStart().StartsWith(';') || string.IsNullOrWhiteSpace(line))) continue;
            if (managed && line.TrimStart().StartsWith('[')) { emitSection = true; continue; }
            if (managed && emitSection) { result.Add(section); emitSection = false; }
            result.Add(line);
        }
        if (managed) throw new InvalidDataException("Incomplete Bay9 section.");
        string prefix = string.Join("\r\n",result).TrimEnd('\r','\n');
        return (prefix.Length==0 ? "" : prefix+"\r\n\r\n")+Begin+"\r\n"+profile.TrimEnd()+"\r\n"+End+"\r\n";
    }

    public static (string Text, string Revision) Preview(EngineIniOptions opt,HardwareProfileDto hw)
    {
        var path = hw.EngineIniPath;
        string revision = RevisionOf(path);
        string existing = revision=="missing" ? "" : File.ReadAllText(path,new UTF8Encoding(false,true));
        if (RevisionOf(path)!=revision) throw new IOException("Engine.ini changed. Refresh preview.");
        return (MergeIni(existing,GenerateEngineIni(opt,hw)),revision);
    }

    private static void CheckIni(string path,string revision)
    {
        if (Mw5SaveService.IsMw5Running()) throw new IOException("Close MW5 first.");
        if (RevisionOf(path)!=revision) throw new IOException("Engine.ini changed. Refresh the preview.");
        if (File.Exists(path) && (File.GetAttributes(path) & (FileAttributes.ReadOnly|FileAttributes.ReparsePoint))!=0)
            throw new IOException("Read-only or linked Engine.ini. No changes made.");
    }
    public static (string Path, string BackupPath, bool BackupCreated) ApplyEngineIni(string content,string iniPath,string revision)
    {
        lock (IniGate)
        {
            CheckIni(iniPath,revision);
            if (string.IsNullOrWhiteSpace(content) || content.Contains('\0')) throw new InvalidDataException("Empty or invalid preview.");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(iniPath))!);
            string bak = iniPath+".bay9_backup";
            bool created = revision!="missing" && !File.Exists(bak);
            if (created) Mw5SaveService.StageReplace(bak,File.ReadAllBytes(iniPath),null,true);
            Mw5SaveService.StageReplace(iniPath, Encoding.UTF8.GetBytes(content.ReplaceLineEndings("\r\n")),
                revision=="missing" ? null : revision, revision=="missing");
            return (iniPath,File.Exists(bak)?bak:"",created);
        }
    }
    public static string RestoreEngineIni(string iniPath,string revision)
    {
        lock (IniGate)
        {
            CheckIni(iniPath,revision);
            byte[] b = File.ReadAllBytes(iniPath+".bay9_backup");
            Mw5SaveService.StageReplace(iniPath,b,revision=="missing"?null:revision,revision=="missing");
            return iniPath;
        }
    }
}


internal sealed class OverlaySettingsDto
{
    public bool Enabled { get; set; } = false;
    public string Corner { get; set; } = "TopRight"; // TopRight, TopLeft, BottomRight, BottomLeft
    public int OpacityPercent { get; set; } = 90;
    public string CycleHotkey { get; set; } = "F9";
    public string CopyHotkey { get; set; } = "F8";
    public int WarningDays { get; set; } = 365;
    public int TravelBufferDays { get; set; } = 60;
    public bool PreviewWhenMw5Closed { get; set; } = false;
    public List<string> OwnedDlcs { get; set; } = new() { "dlc1", "dlc2", "dlc3", "dlc4", "dlc5", "dlc6", "dlc7", "dlc8", "dlc9" };
}

internal sealed class OverlaySnapshotDto
{
    public string SavePath { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool HasReputation { get; set; }
    public int Reputation { get; set; }
    public SaveCampaignProgressDto CampaignProgress { get; set; } = new();
    public string SyncedAtUtc { get; set; } = "";
}

internal sealed class OverlayPriorityItem
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Status { get; set; } = "";
    public string Window { get; set; } = "";
    public string CountdownLabel { get; set; } = "";
    public string TravelBufferLabel { get; set; } = "";
    public string Severity { get; set; } = "ok"; // urgent, warn, info, ok
    public string TargetSystem { get; set; } = "";
    public int MinRep { get; set; }
    public string RepCheckLabel { get; set; } = "";
    public bool RepReady { get; set; } = true;
}

internal sealed class OverlaySideQuestDto
{
    public string Name { get; set; } = "";
    public string Region { get; set; } = "";
    public int MinRep { get; set; } = 1;
    public string Reward { get; set; } = "";
    public bool IsNearby { get; set; }
    public bool RepReady { get; set; } = true;
}

internal sealed class OverlayNavigatorDto
{
    public string CurrentLocation { get; set; } = "Unknown System (Save)";
    public string CurrentRegion { get; set; } = "";
    public string ActiveArcId { get; set; } = "base";
    public string ActiveArcTitle { get; set; } = "Base Campaign";
    public string ActiveStageName { get; set; } = "Active Campaign Objective";
    public string TargetSystem { get; set; } = "Inner Sphere";
    public string TargetRegion { get; set; } = "";
    public int DoneCount { get; set; }
    public int TotalCount { get; set; }
    public int RemainingCount { get; set; }
    public int CurrentStageIndex { get; set; }
    public int RepLevel { get; set; } = 1;
    public int RequiredRep { get; set; } = 1;
    public bool RepReady { get; set; } = true;
    public string RepStatusLabel { get; set; } = "Rep Lv 1";
    public List<OverlaySideQuestDto> NearbySideQuests { get; set; } = new();
    public int TotalActiveSideQuests { get; set; }
    public int ExtraSideQuestCount { get; set; }
    public string NextStageLabel { get; set; } = "Continue current campaign chain";
    public string NextTimedDlcLabel { get; set; } = "No upcoming timed DLC alerts";
    public string NextTimedSeverity { get; set; } = "ok";
}

// Issue/bug is: overlay F9 cycle only toggled between CompactStrip, ExpandedBriefing, and Hidden without a dedicated Tactical Navigator telemetry view.
// Solution is: add TacticalNavigator as mode 1 in the F9 cycle (CompactStrip -> TacticalNavigator -> ExpandedBriefing -> Hidden).
internal enum OverlayDisplayMode
{
    CompactStrip = 0,
    TacticalNavigator = 1,
    ExpandedBriefing = 2,
    Hidden = 3
}

internal static class LiveOverlayService
{
    private static readonly object StateLock = new();
    private static OverlaySettingsDto _settings = new();
    private static OverlaySnapshotDto? _snapshot;
    private static List<OverlayPriorityItem> _cachedItems = new();
    private static OverlayNavigatorDto _cachedNavigator = new();
    private static OverlayDisplayMode _mode = OverlayDisplayMode.CompactStrip;

    private sealed record ArcStageDef(string Name, string TargetSystem, string Region, int MinRep, string[] Tokens);
    private sealed record SideQuestDef(string Name, string Region, int MinRep, string Reward, string[] Tokens);

    // Issue/bug is: Base + DLC 1-9 mission stage lists and High Reward Quest metadata lived only in mw5_decoder.html JavaScript, so the native C# overlay could not compute mission counts, active targets, or nearby side quests.
    // Solution is: mirror the Base + DLC 1-9 stage chains and High Reward Quest / Hero Chain catalog directly in LiveOverlayService for fast cached evaluation on save sync.
    private static readonly Dictionary<string, (string ShortTitle, ArcStageDef[] Stages)> ArcStageCatalog = new(StringComparer.OrdinalIgnoreCase)
    {
        ["base"] = ("Base Campaign", new[]
        {
            new ArcStageDef("Act 1: First Strike (A1M1)", "De Berry (Federated Suns)", "Federated Suns", 1, new[] { "Act 1, Mission 1", "A1M1", "ResolveAct1", "Act 1 Complete", "Act1_Complete" }),
            new ArcStageDef("Act 1: Extraction (A1M2)", "Federated Suns Border", "Federated Suns", 2, new[] { "Act 1, Mission 2", "A1M2", "ResolveAct1", "Act 1 Complete", "Act1_Complete" }),
            new ArcStageDef("Act 1: Wrecking Crew (A1M3)", "Federated Suns Border", "Federated Suns", 3, new[] { "Act 1, Mission 3", "A1M3", "ResolveAct1", "Act 1 Complete", "Act1_Complete" }),
            new ArcStageDef("Act 1: Blackout (A1M4)", "De Berry / Davion Border", "Federated Suns", 4, new[] { "Act 1, Mission 4", "A1M4", "ResolveAct1", "Act 1 Complete", "Act1_Complete" }),
            new ArcStageDef("Act 2: Reckoning", "Capellan Border (Liao Space)", "Capellan Confederation", 5, new[] { "Act 2, Mission 1", "A2M1", "Reckoning", "ResolveAct2", "Act2_Complete" }),
            new ArcStageDef("Act 2: Distress Call", "Capellan / FWL Border", "Capellan Confederation", 7, new[] { "Act 2, Mission 2", "A2M2", "Distress", "ResolveAct2", "Act2_Complete" }),
            new ArcStageDef("Act 2: Lock & Load / Last Stand", "FWL & Kurita Border", "Draconis Combine", 9, new[] { "Act 2, Mission 3", "A2M3", "Act 2, Mission 4", "ResolveAct2", "Act2_Complete" }),
            new ArcStageDef("Act 3: The Crucible (Finale)", "Draconis Combine / Periphery", "Draconis Combine", 12, new[] { "Act 3", "Crucible", "ResolveAct3", "A3MFinal_Complete", "CampaignComplete" })
        }),
        ["dlc1"] = ("DLC 1: Heroes", new[]
        {
            new ArcStageDef("Cantina Network Unlock", "Any Industrial Hub", "Inner Sphere", 3, new[] { "Cantina", "Heroes" })
        }),
        ["dlc2"] = ("DLC 2: Kestrel Lancers", new[]
        {
            new ArcStageDef("Prologue: Operation GALAHAD", "Federated Suns (Priority)", "Federated Suns", 7, new[] { "Galahad", "Kestrel_Prologue" }),
            new ArcStageDef("Act 1: Tigress & Sarna Assault", "Capellan Frontline", "Capellan Confederation", 9, new[] { "Tigress", "Sarna", "Kestrel_Act1" }),
            new ArcStageDef("Act 2 & 3: Battle of Tikonov", "Tikonov (Capellan Space)", "Capellan Confederation", 11, new[] { "Tikonov", "Kestrel_Complete", "DLC2_Complete" })
        }),
        ["dlc3"] = ("DLC 3: Call to Arms", new[]
        {
            new ArcStageDef("Call to Arms - Part 1", "Skye Region (Lyran Space)", "Lyran Commonwealth", 5, new[] { "CallToArms_1", "CallToArms_M1" }),
            new ArcStageDef("Call to Arms - Part 2", "Skye Region (Lyran Space)", "Lyran Commonwealth", 5, new[] { "CallToArms_2", "CallToArms_M2" }),
            new ArcStageDef("Call to Arms - Part 3", "Skye Region (Lyran Space)", "Lyran Commonwealth", 6, new[] { "CallToArms_3", "CallToArms_M3" }),
            new ArcStageDef("Call to Arms - Part 4", "Skye Region (Lyran Space)", "Lyran Commonwealth", 6, new[] { "CallToArms_4", "CallToArms_M4" }),
            new ArcStageDef("Call to Arms - Part 5", "Skye Region (Lyran Space)", "Lyran Commonwealth", 7, new[] { "CallToArms_5", "CallToArms_Complete", "DLC3_Complete" })
        }),
        ["dlc4"] = ("DLC 4: Rasalhague", new[]
        {
            new ArcStageDef("Independence Prologue & Act 1", "Free Rasalhague Republic", "Free Rasalhague Republic", 9, new[] { "Rasalhague_Act1", "Rasalhague_Prologue" }),
            new ArcStageDef("Act 2: Ronin War Finale", "Rasalhague / Kurita Border", "Free Rasalhague Republic", 11, new[] { "Ronin", "Rasalhague_Complete", "DLC4_Complete" })
        }),
        ["dlc5"] = ("DLC 5: Dragon's Gambit", new[]
        {
            new ArcStageDef("War of 3039 Campaign (15 Missions)", "Draconis Combine", "Draconis Combine", 12, new[] { "DragonGambit", "DLC5_Complete" })
        }),
        ["dlc6"] = ("DLC 6: Solaris Showdown", new[]
        {
            new ArcStageDef("Solaris VII Championship & Coup", "Solaris VII (Lyran Space)", "Lyran Commonwealth", 10, new[] { "Solaris_Complete", "DLC6_Complete" })
        }),
        ["dlc7"] = ("DLC 7: Shadow of Kerensky", new[]
        {
            new ArcStageDef("Prologue: Hunting Party", "Alleghe / Rasalhague", "Free Rasalhague Republic", 13, new[] { "HuntingParty", "Kerensky_Prologue" }),
            new ArcStageDef("Clan Invasion Segments 1-3", "Northern Clan Corridors", "Free Rasalhague Republic", 14, new[] { "Kerensky_Complete", "DLC7_Complete" })
        }),
        ["dlc8"] = ("DLC 8: Chaos Reign", new[]
        {
            new ArcStageDef("Chaos Reign Campaign", "Inner Sphere / Clan Front", "Inner Sphere", 14, new[] { "ChaosReign_Complete", "DLC8_Complete" })
        }),
        ["dlc9"] = ("DLC 9: Ashes & Ascension", new[]
        {
            new ArcStageDef("Ashes & Ascension Offensive", "Northern Clan Frontlines", "Inner Sphere", 15, new[] { "Ashes_Complete", "DLC9_Complete" })
        })
    };

    private static readonly SideQuestDef[] SideQuestCatalog =
    {
        new("Bow and Arrow", "Free Worlds League", 7, "Hero Archer ARC-AGC", new[] { "BowAndArrow", "Bow and Arrow", "Agincourt" }),
        new("X Marks the Spot", "Periphery Border", 9, "Hero Corsair COR-PVT", new[] { "XMarksTheSpot", "X Marks the Spot", "Privateer" }),
        new("Crimson Crusade", "Draconis Combine", 7, "Hero Dragon DRG-SDW", new[] { "CrimsonCrusade", "Crimson Crusade", "Sidewinder" }),
        new("Bring Her Home", "Federated Suns", 10, "Hero Victor VTR-BSK", new[] { "BringHerHome", "Bring Her Home", "Basilisk" }),
        new("Stop the Launch", "Lyran Commonwealth", 12, "Hero King Crab KGC-CAR", new[] { "StopTheLaunch", "Stop the Launch", "Carapace" }),
        new("Hazing of the Weak", "Capellan Confederation", 10, "Hero Orion ON1-YAJ", new[] { "HazingOfTheWeak", "Hazing of the Weak" }),
        new("A Legend Reborn", "Lyran Commonwealth", 8, "Hero Rifleman RFL-DNA", new[] { "LegendReborn", "A Legend Reborn", "Diana" }),
        new("Call to Arms (Skye)", "Lyran Commonwealth", 5, "Hatchetman HCT-3F & Melee", new[] { "CallToArms", "Call to Arms", "Skye" }),
        new("Solaris VII Arena", "Solaris VII (Lyran Space)", 4, "Arena Fame & Hero Mechs", new[] { "Solaris VII Arena", "SolarisArena", "Arena" }),
        new("Gather The Elite", "Inner Sphere", 4, "High-Tier Pilot & Gear Chain", new[] { "Gather The Elite", "GatherTheElite" }),
        new("Workers Rebellion", "Federated Suns", 4, "Early Story Cluster & Salvage", new[] { "WorkersRebellion", "Workers Rebellion" }),
        new("Operation Snowshoe", "Lyran Commonwealth", 5, "High Reward Quest Salvage", new[] { "Snowshoe" }),
        new("Operation Mist", "Capellan Confederation", 5, "High Reward Quest Salvage", new[] { "Mist" }),
        new("Operation Chainsaw", "Federated Suns", 5, "High Reward Quest Salvage", new[] { "Chainsaw" }),
        new("Operation Adder", "Draconis Combine", 6, "High Reward Quest Salvage", new[] { "Adder" })
    };
    private static string _saveRootDir = "";
    private static FileSystemWatcher? _watcher;
    private static System.Threading.Timer? _debounceTimer;
    private static string? _pendingSavePath;
    private static Thread? _uiThread;
    private static Bay9OverlayForm? _form;
    private static bool _initialized;
    private static bool _overlayVisible;
    private static bool _attachedToMw5;
    private static string _hotkeyWarning = "";
    private static string _lastCopyToast = "";
    private static DateTime _lastCopyToastUntilUtc = DateTime.MinValue;
    private static long _renderVersion = 1;

    // Issue/bug is: MW5 saves store Reputation as cumulative XP while DLC recommendations use Rep Level 1 to 15.
    // Solution is: share a deterministic RepXpToLevel helper across LiveOverlayService and Bay9OverlayForm.
    public static int RepXpToLevel(int rawVal)
    {
        if (rawVal <= 15) return Math.Max(1, rawVal);
        int[] thresholds = { 0, 150, 450, 850, 1350, 1950, 2650, 3450, 4350, 5350, 6450, 7650, 8950, 10350, 11850 };
        int lvl = 1;
        for (int i = 0; i < thresholds.Length; i++)
        {
            if (rawVal >= thresholds[i]) lvl = i + 1;
        }
        return Math.Min(15, lvl);
    }

    private static readonly Dictionary<string, (string TargetSystem, int MinRep)> DlcMeta = new(StringComparer.OrdinalIgnoreCase)
    {
        ["base"] = ("De Berry / Davion Border", 1),
        ["dlc1"] = ("Any Industrial Hub", 3),
        ["dlc2"] = ("Federated Suns (Priority Transmission)", 7),
        ["dlc3"] = ("Lyran Commonwealth / Skye Region", 5),
        ["dlc4"] = ("Free Rasalhague Republic", 9),
        ["dlc5"] = ("Draconis Combine", 12),
        ["dlc6"] = ("Solaris VII (Lyran Space)", 10),
        ["dlc7"] = ("Alleghe / Free Rasalhague Republic", 13),
        ["dlc8"] = ("Inner Sphere / Clan Front", 14),
        ["dlc9"] = ("Northern Clan Frontlines", 15)
    };

    private static string GetSettingsPath()
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bay9");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "overlay_settings.json");
    }

    public static void Initialize(string saveRootDir)
    {
        lock (StateLock)
        {
            if (_initialized) return;
            _initialized = true;
            _saveRootDir = saveRootDir ?? "";
            LoadSettingsLocked();
        }
        StartSaveWatcher();
        EnsureUiThreadRunning();
        // Issue/bug is: scanning SaveGames synchronously in Initialize delayed Bay9 startup on large save folders.
        // Solution is: load the newest campaign save asynchronously in the background and repaint once ready.
        _ = Task.Run(TryLoadNewestSave);
    }

    public static bool ShouldKeepAppAlive()
    {
        lock (StateLock)
        {
            if (!_settings.Enabled) return false;
            if (_settings.PreviewWhenMw5Closed) return true;
        }
        return Mw5SaveService.IsMw5Running();
    }

    public static void NotifyLoadedSave(SaveLoadResponse loaded)
    {
        if (loaded == null) return;
        lock (StateLock)
        {
            _snapshot = new OverlaySnapshotDto
            {
                SavePath = loaded.SavePath,
                DisplayName = string.IsNullOrWhiteSpace(loaded.DisplayName) ? loaded.FileName : loaded.DisplayName,
                HasReputation = loaded.HasReputation,
                Reputation = loaded.Reputation,
                CampaignProgress = loaded.CampaignProgress ?? new SaveCampaignProgressDto(),
                SyncedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'")
            };
            RebuildPriorityCacheLocked();
            _renderVersion++;
        }
        EnsureWatchingSaveDirectory(loaded.SavePath);
        RequestRepaint();
    }

    private static void EnsureWatchingSaveDirectory(string savePath)
    {
        // Issue/bug is: FileSystemWatcher only monitored the default LocalAppData SaveGames path, missing saves opened from custom or alternate platform folders.
        // Solution is: retarget the watcher to the loaded save's directory whenever it lies outside the current watched root.
        try
        {
            string? dir = Path.GetDirectoryName(savePath);
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return;
            string fullDir = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            bool needsRetarget = false;
            lock (StateLock)
            {
                string curRoot = string.IsNullOrWhiteSpace(_saveRootDir) ? "" : Path.GetFullPath(_saveRootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.IsNullOrEmpty(curRoot) || !fullDir.StartsWith(curRoot, StringComparison.OrdinalIgnoreCase))
                {
                    _saveRootDir = fullDir;
                    needsRetarget = true;
                }
            }
            if (needsRetarget) StartSaveWatcher();
        }
        catch { }
    }

    public static object GetStatus()
    {
        bool mw5Running = Mw5SaveService.IsMw5Running();
        lock (StateLock)
        {
            var top = _cachedItems.FirstOrDefault();
            return new
            {
                Settings = CloneSettings(_settings),
                Mw5Running = mw5Running,
                OverlayVisible = _overlayVisible,
                AttachedToMw5 = _attachedToMw5,
                HotkeyWarning = _hotkeyWarning,
                DisplayMode = _mode.ToString(),
                LastSaveName = _snapshot?.DisplayName ?? "",
                LastSyncedUtc = _snapshot?.SyncedAtUtc ?? "",
                CurrentDate = _snapshot?.CampaignProgress?.CurrentDateDisplay ?? "No save synced",
                PrioritySummary = top == null ? "No upcoming timed DLC alert" : $"{top.Title}: {top.CountdownLabel}",
                PriorityTarget = !string.IsNullOrWhiteSpace(_cachedNavigator.TargetSystem) ? _cachedNavigator.TargetSystem : (top?.TargetSystem ?? ""),
                CurrentLocation = _cachedNavigator.CurrentLocation,
                ActiveTarget = _cachedNavigator.TargetSystem,
                StoryProgress = _cachedNavigator.TotalCount > 0 ? $"{_cachedNavigator.DoneCount}/{_cachedNavigator.TotalCount} Done" : "",
                NearbySideQuestCount = _cachedNavigator.TotalActiveSideQuests
            };
        }
    }

    public static object UpdateSettings(OverlaySettingsDto incoming)
    {
        if (incoming == null) incoming = new OverlaySettingsDto();
        lock (StateLock)
        {
            _settings.Enabled = incoming.Enabled;
            _settings.Corner = NormalizeCorner(incoming.Corner);
            _settings.OpacityPercent = Math.Clamp(incoming.OpacityPercent, 55, 100);
            string cyc = NormalizeHotkey(incoming.CycleHotkey, "F9");
            string cpy = NormalizeHotkey(incoming.CopyHotkey, "F8");
            if (cyc.Equals(cpy, StringComparison.OrdinalIgnoreCase))
            {
                cpy = cyc.Equals("F9", StringComparison.OrdinalIgnoreCase) ? "F8" : "F9";
            }
            _settings.CycleHotkey = cyc;
            _settings.CopyHotkey = cpy;
            _settings.WarningDays = Math.Clamp(incoming.WarningDays, 30, 730);
            _settings.TravelBufferDays = Math.Clamp(incoming.TravelBufferDays, 15, 180);
            _settings.PreviewWhenMw5Closed = incoming.PreviewWhenMw5Closed;
            // Issue/bug is: unowned DLC pathways cluttered live overlay alerts and Tactical Navigator lookahead.
            // Solution is: store normalized OwnedDlcs (dlc1 through dlc9) in OverlaySettingsDto and filter overlay caches against them.
            if (incoming.OwnedDlcs != null)
            {
                _settings.OwnedDlcs = incoming.OwnedDlcs
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Trim().ToLowerInvariant())
                    .Distinct()
                    .ToList();
            }
            if (_settings.Enabled && _mode == OverlayDisplayMode.Hidden)
            {
                _mode = OverlayDisplayMode.CompactStrip;
            }
            RebuildPriorityCacheLocked();
            _renderVersion++;
            SaveSettingsLocked();
        }
        EnsureUiThreadRunning();
        ApplySettingsToForm();
        return GetStatus();
    }

    public static object CycleMode()
    {
        lock (StateLock)
        {
            _mode = _mode switch
            {
                OverlayDisplayMode.CompactStrip => OverlayDisplayMode.TacticalNavigator,
                OverlayDisplayMode.TacticalNavigator => OverlayDisplayMode.ExpandedBriefing,
                OverlayDisplayMode.ExpandedBriefing => OverlayDisplayMode.Hidden,
                _ => OverlayDisplayMode.CompactStrip
            };
            _renderVersion++;
        }
        ApplySettingsToForm();
        return GetStatus();
    }

    public static void Shutdown()
    {
        try { _watcher?.Dispose(); } catch { }
        try { _debounceTimer?.Dispose(); } catch { }
        Bay9OverlayForm? f;
        lock (StateLock) { f = _form; }
        if (f != null && !f.IsDisposed)
        {
            try
            {
                if (f.IsHandleCreated) f.BeginInvoke(new Action(() => f.Close()));
                else f.Close();
            }
            catch { }
        }
    }

    internal static (OverlaySettingsDto Settings, OverlaySnapshotDto? Snapshot, OverlayDisplayMode Mode, List<OverlayPriorityItem> Items, OverlayNavigatorDto Navigator, string CopyToast, long RenderVersion) GetRenderState()
    {
        lock (StateLock)
        {
            string toast = DateTime.UtcNow <= _lastCopyToastUntilUtc ? _lastCopyToast : "";
            return (CloneSettings(_settings), _snapshot, _mode, _cachedItems, _cachedNavigator, toast, _renderVersion);
        }
    }

    internal static void ReportVisibility(bool visible, bool attachedToMw5, string hotkeyWarning)
    {
        lock (StateLock)
        {
            _overlayVisible = visible;
            _attachedToMw5 = attachedToMw5;
            _hotkeyWarning = hotkeyWarning ?? "";
        }
    }

    internal static void HandleCycleHotkey()
    {
        CycleMode();
    }

    internal static string HandleCopyTargetHotkey()
    {
        string target = "";
        lock (StateLock)
        {
            // Issue/bug is: F8 Copy Target only copied the top timed DLC region even when an active campaign or DLC mission target was in focus.
            // Solution is: copy the active Tactical Navigator target first, falling back to the top timed DLC target when unavailable.
            var top = _cachedItems.FirstOrDefault();
            target = !string.IsNullOrWhiteSpace(_cachedNavigator.TargetSystem) && !_cachedNavigator.TargetSystem.Equals("Inner Sphere", StringComparison.OrdinalIgnoreCase)
                ? _cachedNavigator.TargetSystem
                : (top?.TargetSystem ?? _cachedNavigator.TargetSystem ?? "");
            if (!string.IsNullOrWhiteSpace(target))
            {
                _lastCopyToast = $"COPIED TARGET: {target}";
                _lastCopyToastUntilUtc = DateTime.UtcNow.AddSeconds(2.5);
                _renderVersion++;
            }
        }
        RequestRepaint();
        return target;
    }

    private static void RebuildPriorityCacheLocked()
    {
        var result = new List<OverlayPriorityItem>();
        var cp = _snapshot?.CampaignProgress;
        if (cp?.DlcPathways == null || cp.DlcPathways.Count == 0)
        {
            _cachedItems = result;
            _cachedNavigator = new OverlayNavigatorDto();
            return;
        }
        int rep = _snapshot?.Reputation ?? 0;
        bool hasRep = _snapshot?.HasReputation ?? false;
        int bufDays = _settings.TravelBufferDays;

        foreach (var d in cp.DlcPathways)
        {
            if (d == null) continue;
            if (!IsDlcOwnedLocked(d.Id)) continue;
            if (d.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase)) continue;
            if (d.Status.Equals("Missed", StringComparison.OrdinalIgnoreCase)) continue;
            bool isTimed = d.HasExpiry || d.DaysToTrigger.HasValue || d.DaysToDeadline.HasValue;
            if (!isTimed) continue;

            // Issue/bug is: ternary mixing named tuple m with unnamed ("Inner Sphere", 1) erases tuple element names in C# (CS1061).
            // Solution is: explicitly type the tuple variable with TargetSystem and MinRep element names.
            (string TargetSystem, int MinRep) meta = DlcMeta.TryGetValue(d.Id, out var m) ? m : (TargetSystem: "Inner Sphere", MinRep: 1);
            // Issue/bug is: LiveOverlayService compared raw MW5 Reputation XP (such as 875) directly against MinRep Level (1 to 15).
            // Solution is: convert raw Reputation XP to MW5 Rep Level 1 to 15 via RepXpToLevel before comparing and formatting RepCheckLabel.
            int repLevel = RepXpToLevel(rep);
            bool repReady = !hasRep || repLevel >= meta.MinRep;
            string repLbl = hasRep
                ? (repReady ? $"Rep Lv {repLevel}/{meta.MinRep} OK" : $"Rep Lv {repLevel}/{meta.MinRep} LOW")
                : $"Rec. Rep {meta.MinRep}+";

            string countdown;
            string travelLbl;
            string sev;

            if ((d.Status.Equals("Available", StringComparison.OrdinalIgnoreCase) || d.Status.Equals("Active", StringComparison.OrdinalIgnoreCase)) && d.DaysToDeadline.HasValue)
            {
                int left = d.DaysToDeadline.Value;
                countdown = left <= 0 ? "EXPIRES TODAY" : $"OPEN: {left}d LEFT";
                if (left <= 30)
                {
                    sev = "urgent";
                    travelLbl = "CRITICAL: ACCEPT BEFORE JUMPING";
                }
                else if (left <= bufDays)
                {
                    sev = "warn";
                    travelLbl = $"TRAVEL BUFFER <= {bufDays}d";
                }
                else
                {
                    sev = "info";
                    travelLbl = "WINDOW OPEN (CHECK JUMPS)";
                }
            }
            else if (d.DaysToTrigger.HasValue)
            {
                int dt = d.DaysToTrigger.Value;
                if (dt <= 0)
                {
                    countdown = "TRIGGER ACTIVE";
                    sev = "info";
                    travelLbl = "CHECK TRANSMISSIONS";
                }
                else
                {
                    countdown = $"IN {dt}d";
                    if (dt <= 30)
                    {
                        sev = "urgent";
                        travelLbl = "IMMINENT: FINISH REPAIRS";
                    }
                    else if (dt <= 90)
                    {
                        sev = "warn";
                        travelLbl = "PREP LANCES & TRANSIT";
                    }
                    else if (dt <= _settings.WarningDays)
                    {
                        sev = "info";
                        travelLbl = "EARLY WARNING WINDOW";
                    }
                    else
                    {
                        sev = "ok";
                        travelLbl = "ON TRACK";
                    }
                }
            }
            else
            {
                countdown = string.IsNullOrWhiteSpace(d.Countdown) ? d.Status : d.Countdown;
                sev = "ok";
                travelLbl = "NO HARD EXPIRY";
            }

            result.Add(new OverlayPriorityItem
            {
                Id = d.Id,
                Title = d.Title,
                Status = d.Status,
                Window = d.Window,
                CountdownLabel = countdown,
                TravelBufferLabel = travelLbl,
                Severity = sev,
                TargetSystem = meta.TargetSystem,
                MinRep = meta.MinRep,
                RepCheckLabel = repLbl,
                RepReady = repReady
            });
        }

        _cachedItems = result
            .OrderBy(x => x.Severity == "urgent" ? 0 : x.Severity == "warn" ? 1 : x.Severity == "info" ? 2 : 3)
            .ThenBy(x =>
            {
                var src = cp.DlcPathways.FirstOrDefault(p => p.Id == x.Id);
                if (src == null) return 999999;
                if (src.DaysToDeadline.HasValue && (src.Status == "Available" || src.Status == "Active")) return src.DaysToDeadline.Value;
                if (src.DaysToTrigger.HasValue) return 10000 + src.DaysToTrigger.Value;
                return 999999;
            })
            .ToList();

        RebuildNavigatorCacheLocked(cp, rep, hasRep);
    }

    // Issue/bug is: overlay lacked unified 5-part tactical navigation (current system, active destination, story mission counter, nearby side quests, and two-line lookahead).
    // Solution is: compute and cache OverlayNavigatorDto on every save sync from HistoryEvents, ActiveObjectives, TrackedObjective, and DlcPathways.
    private static bool IsDlcOwnedLocked(string? dlcId)
    {
        if (string.IsNullOrWhiteSpace(dlcId)) return true;
        if (dlcId.Equals("base", StringComparison.OrdinalIgnoreCase)) return true;
        if (_settings.OwnedDlcs == null) return true;
        return _settings.OwnedDlcs.Any(x => x.Equals(dlcId, StringComparison.OrdinalIgnoreCase));
    }

    private static void RebuildNavigatorCacheLocked(SaveCampaignProgressDto cp, int rawRep, bool hasRep)
    {
        int repLevel = hasRep ? RepXpToLevel(rawRep) : 1;
        var nav = new OverlayNavigatorDto
        {
            RepLevel = repLevel,
            CurrentRegion = cp.CurrentRegion ?? ""
        };

        if (!string.IsNullOrWhiteSpace(cp.CurrentSystemName))
        {
            nav.CurrentLocation = !string.IsNullOrWhiteSpace(cp.CurrentRegion)
                ? $"{cp.CurrentSystemName} ({cp.CurrentRegion})"
                : cp.CurrentSystemName;
        }
        else
        {
            nav.CurrentLocation = "Unknown System (Save)";
        }

        // 1. Choose active primary arc from owned DLCs and Base Campaign
        var ownedPathways = cp.DlcPathways.Where(d => d != null && IsDlcOwnedLocked(d.Id)).ToList();
        DlcPathwayDto? activeArc = ownedPathways.FirstOrDefault(d =>
            d.HasExpiry && (d.Status.Equals("Active", StringComparison.OrdinalIgnoreCase) || d.Status.Equals("Available", StringComparison.OrdinalIgnoreCase)));
        activeArc ??= ownedPathways.FirstOrDefault(d =>
            d.Id.Equals("base", StringComparison.OrdinalIgnoreCase) && !d.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase));
        activeArc ??= ownedPathways.FirstOrDefault(d =>
            d.Status.Equals("Active", StringComparison.OrdinalIgnoreCase) || d.Status.Equals("Available", StringComparison.OrdinalIgnoreCase));
        activeArc ??= ownedPathways.FirstOrDefault();

        string arcId = activeArc?.Id ?? "base";
        nav.ActiveArcId = arcId;

        var history = cp.HistoryEvents ?? new List<string>();
        var activeObjs = cp.ActiveObjectives ?? new List<string>();
        string tracked = cp.TrackedObjective ?? "";

        bool MatchesAnyToken(IEnumerable<string> pool, string[] tokens) =>
            pool.Any(item => tokens.Any(t => item.Contains(t, StringComparison.OrdinalIgnoreCase)));

        if (ArcStageCatalog.TryGetValue(arcId, out var arcEntry))
        {
            nav.ActiveArcTitle = arcEntry.ShortTitle;
            var stages = arcEntry.Stages;
            nav.TotalCount = stages.Length;

            bool act1Done = history.Any(e => e.Contains("Act1_Complete", StringComparison.OrdinalIgnoreCase) || e.Contains("ResolveAct1", StringComparison.OrdinalIgnoreCase))
                || (activeArc?.Countdown?.Contains("Act 1 Complete", StringComparison.OrdinalIgnoreCase) ?? false);
            bool act2Done = history.Any(e => e.Contains("Act2_Complete", StringComparison.OrdinalIgnoreCase) || e.Contains("ResolveAct2", StringComparison.OrdinalIgnoreCase));
            bool arcCompleted = activeArc?.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase) ?? false;

            int done = 0;
            int activeIdx = -1;
            for (int i = 0; i < stages.Length; i++)
            {
                var st = stages[i];
                bool isDone = arcCompleted;
                if (!isDone && arcId.Equals("base", StringComparison.OrdinalIgnoreCase))
                {
                    if (i <= 3 && act1Done) isDone = true;
                    else if (i <= 6 && act2Done) isDone = true;
                }
                if (!isDone && MatchesAnyToken(history, st.Tokens))
                {
                    isDone = true;
                }
                if (isDone)
                {
                    done++;
                }
                else if (activeIdx < 0)
                {
                    activeIdx = i;
                }
            }

            // If an explicit tracked or active objective matches a later undone stage, elevate that stage as current
            for (int i = 0; i < stages.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(tracked) && stages[i].Tokens.Any(t => tracked.Contains(t, StringComparison.OrdinalIgnoreCase)))
                {
                    if (i >= done) activeIdx = i;
                    break;
                }
            }

            if (activeIdx < 0) activeIdx = Math.Max(0, stages.Length - 1);
            nav.DoneCount = done;
            nav.RemainingCount = Math.Max(0, stages.Length - done);
            nav.CurrentStageIndex = activeIdx;

            var curStage = stages[activeIdx];
            nav.ActiveStageName = done >= stages.Length ? $"{arcEntry.ShortTitle} Complete" : curStage.Name;
            nav.TargetSystem = curStage.TargetSystem;
            nav.TargetRegion = curStage.Region;
            nav.RequiredRep = curStage.MinRep;
            nav.RepReady = !hasRep || repLevel >= curStage.MinRep;
            nav.RepStatusLabel = hasRep
                ? (nav.RepReady ? $"Rep Lv {repLevel}/{curStage.MinRep} OK" : $"Rep Lv {repLevel}/{curStage.MinRep} LOW")
                : $"Rec. Rep {curStage.MinRep}+";

            if (activeIdx + 1 < stages.Length)
            {
                var nextSt = stages[activeIdx + 1];
                nav.NextStageLabel = $"{nextSt.Name} ({nextSt.Region}, Rep {nextSt.MinRep}+)";
            }
            else
            {
                nav.NextStageLabel = $"Finale of {arcEntry.ShortTitle} (Rep {curStage.MinRep}+)";
            }
        }
        else
        {
            nav.ActiveArcTitle = activeArc?.Title ?? "Campaign";
            nav.ActiveStageName = activeArc?.Status ?? "Active";
            nav.TargetSystem = DlcMeta.TryGetValue(arcId, out var dm) ? dm.TargetSystem : "Inner Sphere";
            nav.TargetRegion = nav.TargetSystem;
            nav.DoneCount = 0;
            nav.TotalCount = 1;
            nav.RemainingCount = 1;
        }

        // 2. Match ActiveObjectives against SideQuestCatalog and filter/rank by current or target region
        var matchedQuests = new List<OverlaySideQuestDto>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        bool IsRegionMatch(string questRegion)
        {
            if (string.IsNullOrWhiteSpace(questRegion)) return false;
            if (questRegion.Equals("Inner Sphere", StringComparison.OrdinalIgnoreCase)) return true;
            if (!string.IsNullOrWhiteSpace(nav.CurrentRegion) && questRegion.Contains(nav.CurrentRegion, StringComparison.OrdinalIgnoreCase)) return true;
            if (!string.IsNullOrWhiteSpace(nav.TargetRegion) && questRegion.Contains(nav.TargetRegion, StringComparison.OrdinalIgnoreCase)) return true;
            if (!string.IsNullOrWhiteSpace(nav.TargetSystem) && nav.TargetSystem.Contains(questRegion, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        foreach (string rawObj in activeObjs)
        {
            if (string.IsNullOrWhiteSpace(rawObj)) continue;
            // Skip main campaign Act 1/2/3 step tokens already tracked in the main arc bar
            if (rawObj.Contains("Main Campaign", StringComparison.OrdinalIgnoreCase)
                || rawObj.Contains("ResolveAct", StringComparison.OrdinalIgnoreCase)
                || rawObj.StartsWith("A1M", StringComparison.OrdinalIgnoreCase)
                || rawObj.StartsWith("A2M", StringComparison.OrdinalIgnoreCase)
                || rawObj.StartsWith("A3M", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            SideQuestDef? def = SideQuestCatalog.FirstOrDefault(q =>
                q.Tokens.Any(t => rawObj.Contains(t, StringComparison.OrdinalIgnoreCase)));

            if (def != null)
            {
                if (!seenNames.Add(def.Name)) continue;
                matchedQuests.Add(new OverlaySideQuestDto
                {
                    Name = def.Name,
                    Region = def.Region,
                    MinRep = def.MinRep,
                    Reward = def.Reward,
                    IsNearby = IsRegionMatch(def.Region),
                    RepReady = !hasRep || repLevel >= def.MinRep
                });
            }
            else if (rawObj.Length >= 3 && rawObj.Length <= 48 && !rawObj.Contains("Tutorial", StringComparison.OrdinalIgnoreCase))
            {
                string clean = rawObj.Replace("StoryCluster_", "").Replace("Story Cluster ", "").Replace("_Prompt", "").Replace('_', ' ').Trim();
                if (clean.Length < 3 || !seenNames.Add(clean)) continue;
                string fallbackRegion = !string.IsNullOrWhiteSpace(nav.CurrentRegion) ? nav.CurrentRegion : nav.TargetRegion;
                if (string.IsNullOrWhiteSpace(fallbackRegion)) fallbackRegion = "Inner Sphere";
                matchedQuests.Add(new OverlaySideQuestDto
                {
                    Name = clean,
                    Region = fallbackRegion,
                    MinRep = Math.Max(1, Math.Min(repLevel, 5)),
                    Reward = "Active Side Objective",
                    IsNearby = true,
                    RepReady = true
                });
            }
        }

        var orderedQuests = matchedQuests
            .OrderByDescending(q => q.IsNearby)
            .ThenByDescending(q => q.RepReady)
            .ThenBy(q => q.MinRep)
            .ToList();

        nav.TotalActiveSideQuests = orderedQuests.Count;
        nav.NearbySideQuests = orderedQuests.Take(3).ToList();
        nav.ExtraSideQuestCount = Math.Max(0, orderedQuests.Count - nav.NearbySideQuests.Count);

        // 3. Build Next Timed DLC Horizon line from _cachedItems
        var topTimed = _cachedItems.FirstOrDefault();
        if (topTimed != null)
        {
            nav.NextTimedDlcLabel = $"{topTimed.Title}: {topTimed.CountdownLabel} | {topTimed.TravelBufferLabel} | {topTimed.RepCheckLabel}";
            nav.NextTimedSeverity = topTimed.Severity;
        }
        else
        {
            nav.NextTimedDlcLabel = "No upcoming timed DLC windows";
            nav.NextTimedSeverity = "ok";
        }

        _cachedNavigator = nav;
    }

    private static void StartSaveWatcher()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_saveRootDir) || !Directory.Exists(_saveRootDir)) return;
            _watcher?.Dispose();
            _watcher = new FileSystemWatcher(_saveRootDir, "*.sav")
            {
                IncludeSubdirectories = true,
                InternalBufferSize = 65536,
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size
            };
            _watcher.Changed += OnSaveFileEvent;
            _watcher.Created += OnSaveFileEvent;
            _watcher.Renamed += OnSaveFileRenamed;
            _watcher.Error += (_, _) => _ = Task.Run(() => { Thread.Sleep(500); StartSaveWatcher(); TryLoadNewestSave(); });
            _watcher.EnableRaisingEvents = true;
        }
        catch { }
    }

    private static void OnSaveFileEvent(object sender, FileSystemEventArgs e)
    {
        ScheduleSaveRead(e.FullPath);
    }

    private static void OnSaveFileRenamed(object sender, RenamedEventArgs e)
    {
        ScheduleSaveRead(e.FullPath);
    }

    private static bool IsCampaignSaveCandidate(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        string name = Path.GetFileName(path);
        if (!name.EndsWith(".sav", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.Contains(".bak_", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.EndsWith("_Backup.sav", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.StartsWith("blocked_contacts_", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.StartsWith("saved_contacts_", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.Equals("UserSaveMetaData.sav", StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    private static void ScheduleSaveRead(string fullPath)
    {
        if (!IsCampaignSaveCandidate(fullPath)) return;
        lock (StateLock)
        {
            _pendingSavePath = fullPath;
            _debounceTimer?.Dispose();
            _debounceTimer = new System.Threading.Timer(_ => ProcessPendingSave(), null, 350, Timeout.Infinite);
        }
    }

    private static void ProcessPendingSave()
    {
        string? path;
        lock (StateLock) { path = _pendingSavePath; }
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;

        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                var fi = new FileInfo(path);
                if (fi.Length < 10240) return;
                var snap = Mw5SaveService.ReadOverlaySnapshot(path);
                lock (StateLock)
                {
                    _snapshot = snap;
                    RebuildPriorityCacheLocked();
                    _renderVersion++;
                }
                RequestRepaint();
                return;
            }
            catch
            {
                Thread.Sleep(150);
            }
        }
    }

    private static void TryLoadNewestSave()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_saveRootDir) || !Directory.Exists(_saveRootDir)) return;
            var newest = Directory.EnumerateFiles(_saveRootDir, "*.sav", SearchOption.AllDirectories)
                .Where(IsCampaignSaveCandidate)
                .Select(f => new FileInfo(f))
                .Where(fi => fi.Length >= 10240)
                .OrderByDescending(fi => fi.LastWriteTimeUtc)
                .FirstOrDefault();
            if (newest != null)
            {
                var snap = Mw5SaveService.ReadOverlaySnapshot(newest.FullName);
                lock (StateLock)
                {
                    if (_snapshot == null)
                    {
                        _snapshot = snap;
                        RebuildPriorityCacheLocked();
                        _renderVersion++;
                    }
                }
                RequestRepaint();
            }
        }
        catch { }
    }

    private static void EnsureUiThreadRunning()
    {
        lock (StateLock)
        {
            if (_uiThread != null && _uiThread.IsAlive) return;
            _uiThread = new Thread(() =>
            {
                try
                {
                    try { System.Windows.Forms.Application.EnableVisualStyles(); } catch { }
                    var form = new Bay9OverlayForm();
                    lock (StateLock) { _form = form; }
                    System.Windows.Forms.Application.Run(form);
                }
                catch { }
            });
            _uiThread.SetApartmentState(ApartmentState.STA);
            _uiThread.IsBackground = true;
            _uiThread.Start();
        }
    }

    private static void ApplySettingsToForm()
    {
        Bay9OverlayForm? f;
        lock (StateLock) { f = _form; }
        if (f != null && !f.IsDisposed && f.IsHandleCreated)
        {
            try { f.BeginInvoke(new Action(() => f.SyncSettingsAndLayout())); } catch { }
        }
    }

    private static void RequestRepaint()
    {
        Bay9OverlayForm? f;
        lock (StateLock) { f = _form; }
        if (f != null && !f.IsDisposed && f.IsHandleCreated)
        {
            try { f.BeginInvoke(new Action(() => f.RefreshOverlayVisuals())); } catch { }
        }
    }

    private static void LoadSettingsLocked()
    {
        try
        {
            string p = GetSettingsPath();
            if (File.Exists(p))
            {
                var loaded = JsonConvert.DeserializeObject<OverlaySettingsDto>(File.ReadAllText(p, Encoding.UTF8));
                if (loaded != null)
                {
                    _settings = loaded;
                    _settings.Corner = NormalizeCorner(_settings.Corner);
                    _settings.OpacityPercent = Math.Clamp(_settings.OpacityPercent, 55, 100);
                    _settings.CycleHotkey = NormalizeHotkey(_settings.CycleHotkey, "F9");
                    _settings.CopyHotkey = NormalizeHotkey(_settings.CopyHotkey, "F8");
                    if (_settings.CycleHotkey.Equals(_settings.CopyHotkey, StringComparison.OrdinalIgnoreCase))
                        _settings.CopyHotkey = _settings.CycleHotkey == "F9" ? "F8" : "F9";
                }
            }
        }
        catch { }
    }

    private static void SaveSettingsLocked()
    {
        try
        {
            File.WriteAllText(GetSettingsPath(), JsonConvert.SerializeObject(_settings, Formatting.Indented), new UTF8Encoding(false));
        }
        catch { }
    }

    private static OverlaySettingsDto CloneSettings(OverlaySettingsDto s) => new()
    {
        Enabled = s.Enabled,
        Corner = s.Corner,
        OpacityPercent = s.OpacityPercent,
        CycleHotkey = s.CycleHotkey,
        CopyHotkey = s.CopyHotkey,
        WarningDays = s.WarningDays,
        TravelBufferDays = s.TravelBufferDays,
        PreviewWhenMw5Closed = s.PreviewWhenMw5Closed
    };

    private static string NormalizeCorner(string? c) => c switch
    {
        "TopLeft" => "TopLeft",
        "BottomRight" => "BottomRight",
        "BottomLeft" => "BottomLeft",
        _ => "TopRight"
    };

    private static string NormalizeHotkey(string? k, string fallback) => (k ?? "").Trim().ToUpperInvariant() switch
    {
        "F6" => "F6",
        "F7" => "F7",
        "F8" => "F8",
        "F9" => "F9",
        "F11" => "F11",
        _ => fallback
    };

    internal static uint KeyNameToVk(string key) => key.ToUpperInvariant() switch
    {
        "F6" => 0x75,
        "F7" => 0x76,
        "F8" => 0x77,
        "F9" => 0x78,
        "F11" => 0x7A,
        _ => 0x78
    };
}

internal sealed class Bay9OverlayForm : System.Windows.Forms.Form
{
    private const int WM_HOTKEY = 0x0312;
    private const int HOTKEY_CYCLE_ID = 0xB901;
    private const int HOTKEY_COPY_ID = 0xB902;
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private static readonly IntPtr HWND_TOPMOST = new(-1);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    private readonly System.Windows.Forms.Timer _pollTimer;
    private bool _hotkeysRegistered;
    private bool _allowVisible;
    private string _regCycleKey = "";
    private string _regCopyKey = "";
    private string _hotkeyWarning = "";
    private IntPtr _cachedMw5Hwnd = IntPtr.Zero;
    private System.Drawing.Rectangle _lastPlacedBounds = System.Drawing.Rectangle.Empty;
    private double _lastOpacity = -1;
    private long _lastPaintedVersion = -1;
    private bool _hadCopyToastLastPaint;

    // Issue/bug is: allocating GDI SolidBrush, Pen, Font, and StringFormat on every OnPaint created avoidable GDI churn.
    // Solution is: cache reusable GDI resources on the form instance and dispose them cleanly in Dispose(bool).
    private readonly System.Drawing.SolidBrush _bgBrush = new(System.Drawing.Color.FromArgb(13, 19, 29));
    private readonly System.Drawing.SolidBrush _panelBrush = new(System.Drawing.Color.FromArgb(20, 29, 43));
    private readonly System.Drawing.SolidBrush _subPanelBrush = new(System.Drawing.Color.FromArgb(16, 24, 36));
    private readonly System.Drawing.SolidBrush _barTrackBrush = new(System.Drawing.Color.FromArgb(35, 48, 68));
    private readonly System.Drawing.Pen _borderPen = new(System.Drawing.Color.FromArgb(58, 76, 102), 1);
    // Issue/bug is: Bay9OverlayForm painted a plain flat rectangle without the storyboard 4-corner tactical amber brackets.
    // Solution is: cache a reusable amber _bracketPen (disposed in Dispose) and paint 4-corner L-brackets on the overlay frame and priority card.
    private readonly System.Drawing.Pen _bracketPen = new(System.Drawing.Color.FromArgb(245, 158, 11), 2.5f);
    private readonly System.Drawing.SolidBrush _accentBrush = new(System.Drawing.Color.FromArgb(242, 153, 46));
    private readonly System.Drawing.SolidBrush _textBrush = new(System.Drawing.Color.FromArgb(236, 242, 250));
    private readonly System.Drawing.SolidBrush _mutedBrush = new(System.Drawing.Color.FromArgb(148, 163, 184));
    private readonly System.Drawing.SolidBrush _urgentBrush = new(System.Drawing.Color.FromArgb(239, 68, 68));
    private readonly System.Drawing.SolidBrush _warnBrush = new(System.Drawing.Color.FromArgb(245, 158, 11));
    private readonly System.Drawing.SolidBrush _infoBrush = new(System.Drawing.Color.FromArgb(56, 189, 248));
    private readonly System.Drawing.SolidBrush _okBrush = new(System.Drawing.Color.FromArgb(34, 197, 94));
    // Issue/bug is: live overlay used Segoe UI while Bay9's tactical HUD default switched to Bahnschrift.
    // Solution is: use Bahnschrift in Bay9OverlayForm so the in-game HUD matches the main app font.
    private readonly System.Drawing.Font _titleFont = new("Bahnschrift", 8.5f, System.Drawing.FontStyle.Bold);
    private readonly System.Drawing.Font _mainFont = new("Bahnschrift", 9.0f, System.Drawing.FontStyle.Bold);
    private readonly System.Drawing.Font _subFont = new("Bahnschrift", 8.0f, System.Drawing.FontStyle.Regular);
    private readonly System.Drawing.StringFormat _sfClip = new(System.Drawing.StringFormatFlags.NoWrap)
    {
        Trimming = System.Drawing.StringTrimming.EllipsisCharacter
    };

    public Bay9OverlayForm()
    {
        FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = System.Windows.Forms.FormStartPosition.Manual;
        BackColor = System.Drawing.Color.FromArgb(13, 19, 29);
        DoubleBuffered = true;
        Width = 540;
        Height = 64;
        Opacity = 0.90;

        _pollTimer = new System.Windows.Forms.Timer { Interval = 750 };
        _pollTimer.Tick += (_, _) => SyncSettingsAndLayout();
        _pollTimer.Start();
    }

    protected override bool ShowWithoutActivation => true;

    // Issue/bug is: Application.Run(form) forces Visible = true on startup even when the overlay is disabled or MW5 is closed.
    // Solution is: gate SetVisibleCore with _allowVisible so the overlay never flashes on startup.
    protected override void SetVisibleCore(bool value)
    {
        if (value && !_allowVisible)
        {
            if (!IsHandleCreated) CreateHandle();
            base.SetVisibleCore(false);
            return;
        }
        base.SetVisibleCore(value);
    }

    protected override System.Windows.Forms.CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOPMOST | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        SyncSettingsAndLayout();
    }

    protected override void OnFormClosing(System.Windows.Forms.FormClosingEventArgs e)
    {
        _pollTimer.Stop();
        UnregisterHotkeysSafe();
        LiveOverlayService.ReportVisibility(false, false, "");
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _pollTimer.Dispose();
            _bgBrush.Dispose();
            _panelBrush.Dispose();
            _subPanelBrush.Dispose();
            _barTrackBrush.Dispose();
            _borderPen.Dispose();
            _bracketPen.Dispose();
            _accentBrush.Dispose();
            _textBrush.Dispose();
            _mutedBrush.Dispose();
            _urgentBrush.Dispose();
            _warnBrush.Dispose();
            _infoBrush.Dispose();
            _okBrush.Dispose();
            _titleFont.Dispose();
            _mainFont.Dispose();
            _subFont.Dispose();
            _sfClip.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void WndProc(ref System.Windows.Forms.Message m)
    {
        if (m.Msg == WM_HOTKEY)
        {
            int id = m.WParam.ToInt32();
            if (id == HOTKEY_CYCLE_ID)
            {
                LiveOverlayService.HandleCycleHotkey();
            }
            else if (id == HOTKEY_COPY_ID)
            {
                string target = LiveOverlayService.HandleCopyTargetHotkey();
                if (!string.IsNullOrWhiteSpace(target))
                {
                    try { System.Windows.Forms.Clipboard.SetText(target); } catch { }
                }
            }
        }
        base.WndProc(ref m);
    }

    public void RefreshOverlayVisuals()
    {
        _lastPaintedVersion = -1;
        if (Visible) Invalidate();
    }

    public void SyncSettingsAndLayout()
    {
        var (settings, _, mode, items, nav, copyToast, version) = LiveOverlayService.GetRenderState();
        double targetOp = Math.Clamp(settings.OpacityPercent, 55, 100) / 100.0;
        if (Math.Abs(targetOp - _lastOpacity) > 0.001)
        {
            Opacity = targetOp;
            _lastOpacity = targetOp;
        }

        if (!settings.Enabled)
        {
            UnregisterHotkeysSafe();
            _allowVisible = false;
            if (Visible) Hide();
            _lastPlacedBounds = System.Drawing.Rectangle.Empty;
            LiveOverlayService.ReportVisibility(false, false, "");
            return;
        }

        // Issue/bug is: minimized windows report off-screen coordinates (-32000) and unclamped window rects could place the overlay partially off-monitor.
        // Solution is: reject minimized windows via IsIconic and clamp the final overlay rectangle inside the active screen bounds.
        IntPtr mw5Hwnd = FindMw5WindowHandle();
        bool mw5Foreground = mw5Hwnd != IntPtr.Zero && !IsIconic(mw5Hwnd) && GetForegroundWindow() == mw5Hwnd;
        bool activeContext = mw5Foreground || settings.PreviewWhenMw5Closed;

        // Issue/bug is: registering global hotkeys while MW5 was unfocused hijacked F8/F9 in other desktop apps.
        // Solution is: register hotkeys only when MW5 is foreground (or preview is active) and unregister immediately on Alt-Tab.
        if (activeContext)
        {
            EnsureHotkeys(settings.CycleHotkey, settings.CopyHotkey);
        }
        else
        {
            UnregisterHotkeysSafe();
        }

        if (!activeContext || mode == OverlayDisplayMode.Hidden)
        {
            _allowVisible = false;
            if (Visible) Hide();
            _lastPlacedBounds = System.Drawing.Rectangle.Empty;
            LiveOverlayService.ReportVisibility(false, mw5Foreground, _hotkeyWarning);
            return;
        }

        // Issue/bug is: overlay window sizing only handled CompactStrip (64px) and ExpandedBriefing, clipping the 2-line CompactStrip and 5-part TacticalNavigator modes.
        // Solution is: compute exact per-mode dimensions for CompactStrip (560x74), TacticalNavigator (580 x dynamic side-quest height), and ExpandedBriefing (560 x dynamic DLC rows).
        int rowCount = Math.Min(items.Count, 6);
        int sideCount = Math.Max(1, Math.Min(nav.NearbySideQuests.Count, 3));
        int targetW = mode switch
        {
            OverlayDisplayMode.TacticalNavigator => 580,
            OverlayDisplayMode.ExpandedBriefing => 560,
            _ => 560
        };
        int targetH = mode switch
        {
            OverlayDisplayMode.TacticalNavigator => 224 + sideCount * 20,
            OverlayDisplayMode.ExpandedBriefing => 138 + Math.Max(1, rowCount) * 26,
            _ => 74
        };

        System.Drawing.Rectangle anchorRect;
        if (mw5Foreground && GetWindowRect(mw5Hwnd, out RECT wr) && (wr.Right - wr.Left) > 300 && (wr.Bottom - wr.Top) > 200)
        {
            anchorRect = new System.Drawing.Rectangle(wr.Left, wr.Top, wr.Right - wr.Left, wr.Bottom - wr.Top);
        }
        else
        {
            anchorRect = System.Windows.Forms.Screen.PrimaryScreen?.WorkingArea ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);
        }

        int margin = 16;
        int x = settings.Corner.Contains("Left") ? anchorRect.Left + margin : anchorRect.Right - targetW - margin;
        int y = settings.Corner.Contains("Bottom") ? anchorRect.Bottom - targetH - margin : anchorRect.Top + margin;

        var screenBounds = mw5Foreground
            ? System.Windows.Forms.Screen.FromHandle(mw5Hwnd).Bounds
            : (System.Windows.Forms.Screen.PrimaryScreen?.WorkingArea ?? anchorRect);
        x = Math.Clamp(x, screenBounds.Left + 4, Math.Max(screenBounds.Left + 4, screenBounds.Right - targetW - 4));
        y = Math.Clamp(y, screenBounds.Top + 4, Math.Max(screenBounds.Top + 4, screenBounds.Bottom - targetH - 4));

        var targetBounds = new System.Drawing.Rectangle(x, y, targetW, targetH);
        bool needsMove = !Visible || targetBounds != _lastPlacedBounds;
        bool toastExpired = _hadCopyToastLastPaint && string.IsNullOrEmpty(copyToast);
        bool needsPaint = needsMove || version != _lastPaintedVersion || toastExpired;

        if (needsMove)
        {
            _allowVisible = true;
            SetWindowPos(Handle, HWND_TOPMOST, x, y, targetW, targetH, SWP_NOACTIVATE | SWP_SHOWWINDOW);
            if (!Visible) Visible = true;
            _lastPlacedBounds = targetBounds;
        }

        LiveOverlayService.ReportVisibility(true, mw5Foreground, _hotkeyWarning);
        if (needsPaint)
        {
            Invalidate();
        }
    }

    private void EnsureHotkeys(string cycleKey, string copyKey)
    {
        if (!IsHandleCreated) return;
        if (_hotkeysRegistered && _regCycleKey == cycleKey && _regCopyKey == copyKey) return;
        UnregisterHotkeysSafe();
        bool okCyc = RegisterHotKey(Handle, HOTKEY_CYCLE_ID, 0, LiveOverlayService.KeyNameToVk(cycleKey));
        bool okCpy = RegisterHotKey(Handle, HOTKEY_COPY_ID, 0, LiveOverlayService.KeyNameToVk(copyKey));
        _regCycleKey = cycleKey;
        _regCopyKey = copyKey;
        _hotkeysRegistered = true;
        if (!okCyc && !okCpy) _hotkeyWarning = $"{cycleKey} and {copyKey} are in use by another app";
        else if (!okCyc) _hotkeyWarning = $"{cycleKey} is in use by another app";
        else if (!okCpy) _hotkeyWarning = $"{copyKey} is in use by another app";
        else _hotkeyWarning = "";
    }

    private void UnregisterHotkeysSafe()
    {
        if (!_hotkeysRegistered || !IsHandleCreated) return;
        try { UnregisterHotKey(Handle, HOTKEY_CYCLE_ID); } catch { }
        try { UnregisterHotKey(Handle, HOTKEY_COPY_ID); } catch { }
        _hotkeysRegistered = false;
    }

    private IntPtr FindMw5WindowHandle()
    {
        // Issue/bug is: enumerating Process.GetProcessesByName every 750ms without disposing Process handles leaked OS handles.
        // Solution is: validate the cached HWND first via IsWindow and dispose every Process handle in a finally block.
        if (_cachedMw5Hwnd != IntPtr.Zero && IsWindow(_cachedMw5Hwnd))
        {
            return _cachedMw5Hwnd;
        }
        _cachedMw5Hwnd = IntPtr.Zero;
        foreach (string procName in new[] { "MechWarrior-Win64-Shipping", "MW5Mercs" })
        {
            Process[]? procs = null;
            try
            {
                procs = Process.GetProcessesByName(procName);
                foreach (var p in procs)
                {
                    if (p.MainWindowHandle != IntPtr.Zero)
                    {
                        _cachedMw5Hwnd = p.MainWindowHandle;
                        return _cachedMw5Hwnd;
                    }
                }
            }
            catch { }
            finally
            {
                if (procs != null)
                {
                    foreach (var p in procs)
                    {
                        try { p.Dispose(); } catch { }
                    }
                }
            }
        }
        return IntPtr.Zero;
    }

    // Issue/bug is: Bay9OverlayForm painted 90-degree square corner lines instead of the storyboard's 45-degree chamfered octagonal double-line HUD frame.
    // Solution is: draw an anti-aliased 45-degree chamfered outer frame, recessed inner chamfered hairline, and 45-degree beveled amber corner caps.
    private void DrawTacticalCorners(System.Drawing.Graphics g, int x, int y, int w, int h, int arm)
    {
        var prevMode = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int r = x + w;
        int b = y + h;
        int c = Math.Min(9, Math.Max(5, arm / 2));
        var outer = new[]
        {
            new System.Drawing.Point(x + c, y), new System.Drawing.Point(r - c, y),
            new System.Drawing.Point(r, y + c), new System.Drawing.Point(r, b - c),
            new System.Drawing.Point(r - c, b), new System.Drawing.Point(x + c, b),
            new System.Drawing.Point(x, b - c), new System.Drawing.Point(x, y + c)
        };
        g.DrawPolygon(_borderPen, outer);
        int ix = x + 4, iy = y + 4, ir = r - 4, ib = b - 4, ic = Math.Max(3, c - 2);
        if (ir > ix + 16 && ib > iy + 16)
        {
            var inner = new[]
            {
                new System.Drawing.Point(ix + ic, iy), new System.Drawing.Point(ir - ic, iy),
                new System.Drawing.Point(ir, iy + ic), new System.Drawing.Point(ir, ib - ic),
                new System.Drawing.Point(ir - ic, ib), new System.Drawing.Point(ix + ic, ib),
                new System.Drawing.Point(ix, ib - ic), new System.Drawing.Point(ix, iy + ic)
            };
            g.DrawPolygon(_borderPen, inner);
        }
        g.DrawLines(_bracketPen, new[] { new System.Drawing.Point(x, y + arm), new System.Drawing.Point(x, y + c), new System.Drawing.Point(x + c, y), new System.Drawing.Point(x + arm, y) });
        g.DrawLines(_bracketPen, new[] { new System.Drawing.Point(r - arm, y), new System.Drawing.Point(r - c, y), new System.Drawing.Point(r, y + c), new System.Drawing.Point(r, y + arm) });
        g.DrawLines(_bracketPen, new[] { new System.Drawing.Point(x, b - arm), new System.Drawing.Point(x, b - c), new System.Drawing.Point(x + c, b), new System.Drawing.Point(x + arm, b) });
        g.DrawLines(_bracketPen, new[] { new System.Drawing.Point(r - arm, b), new System.Drawing.Point(r - c, b), new System.Drawing.Point(r, b - c), new System.Drawing.Point(r, b - arm) });
        g.SmoothingMode = prevMode;
    }

    protected override void OnPaint(System.Windows.Forms.PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        var (settings, snap, mode, items, nav, copyToast, version) = LiveOverlayService.GetRenderState();
        _lastPaintedVersion = version;
        _hadCopyToastLastPaint = !string.IsNullOrEmpty(copyToast);
        var top = items.FirstOrDefault();

        g.FillRectangle(_bgBrush, 0, 0, Width, Height);
        DrawTacticalCorners(g, 1, 1, Width - 2, Height - 2, 18);

        string saveLabel = string.IsNullOrWhiteSpace(snap?.DisplayName) ? "Waiting for MW5 Save" : snap.DisplayName;
        string dateLabel = snap?.CampaignProgress?.CurrentDateDisplay ?? "Date Unknown";
        string repLabel = snap != null && snap.HasReputation ? $"Rep Lv {LiveOverlayService.RepXpToLevel(snap.Reputation)}" : "";

        // Issue/bug is: Bay9OverlayForm priority green bar overlapped the priority panel's left chamfered amber corners, list-row green pips sat slightly low against text baselines, and edge text sat too close to the outer chamfered corners.
        // Solution is: inset header/footer margins cleanly inside the chamfered frame, place the priority severity pip inside the inner chamfered box (x=18, y=38, h=36), and vertically center row pips (y+1, h=12) at x=14.
        g.DrawString("BAY9 LIVE HUD", _titleFont, _accentBrush, 14, 9);
        string hkText = $"{settings.CycleHotkey}: Mode  {settings.CopyHotkey}: Copy";
        var hkSize = g.MeasureString(hkText, _subFont);
        float hdrMidW = Math.Max(80, Width - hkSize.Width - 134);
        g.DrawString($"{dateLabel} | {saveLabel}" + (string.IsNullOrEmpty(repLabel) ? "" : $" | {repLabel}"), _subFont, _mutedBrush, new System.Drawing.RectangleF(110, 10, hdrMidW, 18), _sfClip);
        g.DrawString(hkText, _subFont, _mutedBrush, Width - hkSize.Width - 14, 10);

        if (!string.IsNullOrWhiteSpace(copyToast))
        {
            g.DrawString(copyToast, _mainFont, _okBrush, new System.Drawing.RectangleF(14, 34, Width - 28, 22), _sfClip);
            return;
        }

        if (mode == OverlayDisplayMode.CompactStrip)
        {
            // Issue/bug is: CompactStrip only showed a single timed-DLC line and omitted where the player is, active destination, and story mission progress.
            // Solution is: render a clean 2-line CompactStrip showing HERE -> TARGET + Story X/Y Done (Z Left) on line 1 and NEXT TIMED DLC on line 2.
            var sevBrush = GetSeverityBrush(nav.NextTimedSeverity);
            g.FillRectangle(sevBrush, 14, 31, 4, 30);

            string progText = nav.TotalCount > 0 ? $"Story: {nav.DoneCount}/{nav.TotalCount} Done ({nav.RemainingCount} Left)" : nav.ActiveArcTitle;
            float progW = Math.Min(210f, g.MeasureString(progText, _subFont).Width + 6f);
            float routeW = Math.Max(140f, Width - progW - 44f);
            g.DrawString($"{nav.CurrentLocation} -> {nav.TargetSystem}", _mainFont, _textBrush, new System.Drawing.RectangleF(24, 29, routeW, 19), _sfClip);
            g.DrawString(progText, _subFont, _accentBrush, new System.Drawing.RectangleF(Width - progW - 14f, 30, progW, 18), _sfClip);

            string line2 = top != null ? $"NEXT TIMED: {nav.NextTimedDlcLabel}" : $"NEXT: {nav.NextStageLabel}";
            g.DrawString(line2, _subFont, sevBrush, new System.Drawing.RectangleF(24, 49, Width - 38f, 18), _sfClip);
            return;
        }

        if (mode == OverlayDisplayMode.TacticalNavigator)
        {
            // Issue/bug is: players had to switch back to Bay9 to see current location, active destination, mission chain progress, nearby side quests, and upcoming lookahead.
            // Solution is: render the 5-part Tactical Navigator card with chamfered panels, a segmented Story/DLC progress bar, top 3 area side quests, and a 2-line Immediately After lookahead.
            // 1. Where You Are -> Where You Need To Be
            g.FillRectangle(_panelBrush, 12, 30, Width - 24, 54);
            DrawTacticalCorners(g, 12, 30, Width - 24, 54, 12);
            var repBrush = nav.RepReady ? _okBrush : _warnBrush;
            g.FillRectangle(repBrush, 20, 38, 4, 38);
            g.DrawString($"HERE: {nav.CurrentLocation}   ->   TARGET: {nav.TargetSystem}", _mainFont, _textBrush, new System.Drawing.RectangleF(30, 36, Width - 48, 20), _sfClip);
            g.DrawString($"ACTIVE: {nav.ActiveArcTitle} | {nav.ActiveStageName}  ({nav.RepStatusLabel})", _subFont, _accentBrush, new System.Drawing.RectangleF(30, 58, Width - 48, 18), _sfClip);

            // 2. Story/DLC Chain Mission Counter + Segmented Progress Bar
            int py = 92;
            string chainLabel = nav.TotalCount > 0
                ? $"STORY / DLC CHAIN: {nav.DoneCount}/{nav.TotalCount} DONE ({nav.RemainingCount} LEFT)"
                : $"STORY / DLC CHAIN: {nav.ActiveArcTitle}";
            g.DrawString(chainLabel, _titleFont, _accentBrush, new System.Drawing.RectangleF(14, py, Width - 180, 16), _sfClip);
            string scopeHint = "Story/DLC Only";
            var scopeSz = g.MeasureString(scopeHint, _subFont);
            g.DrawString(scopeHint, _subFont, _mutedBrush, Width - scopeSz.Width - 14, py);

            int segTotal = Math.Max(1, nav.TotalCount);
            int barX = 14;
            int barY = py + 18;
            int barW = Width - 28;
            int gap = 3;
            float segW = Math.Max(6f, (barW - gap * (segTotal - 1)) / (float)segTotal);
            for (int i = 0; i < segTotal; i++)
            {
                var sb = i < nav.DoneCount ? _okBrush : (i == nav.DoneCount ? _warnBrush : _barTrackBrush);
                float sx = barX + i * (segW + gap);
                g.FillRectangle(sb, sx, barY, segW, 8);
            }

            // 3. Side Quests in Area (Top 3 + overflow readout)
            int sy = barY + 16;
            g.DrawString("SIDE QUESTS IN AREA", _titleFont, _accentBrush, 14, sy);
            if (nav.ExtraSideQuestCount > 0)
            {
                string moreTxt = $"+{nav.ExtraSideQuestCount} more in Bay9";
                var moreSz = g.MeasureString(moreTxt, _subFont);
                g.DrawString(moreTxt, _subFont, _infoBrush, Width - moreSz.Width - 14, sy);
            }
            sy += 18;

            if (nav.NearbySideQuests.Count == 0)
            {
                g.DrawString("No active regional side quests detected in this save.", _subFont, _mutedBrush, new System.Drawing.RectangleF(14, sy, Width - 28, 18), _sfClip);
                sy += 20;
            }
            else
            {
                foreach (var sq in nav.NearbySideQuests.Take(3))
                {
                    var sqBrush = sq.RepReady ? (sq.IsNearby ? _okBrush : _infoBrush) : _warnBrush;
                    g.FillRectangle(sqBrush, 14, sy + 2, 4, 12);
                    g.DrawString(sq.Name, _subFont, _textBrush, new System.Drawing.RectangleF(24, sy, 170, 18), _sfClip);
                    g.DrawString($"{sq.Region} (Rep {sq.MinRep}+)", _subFont, _mutedBrush, new System.Drawing.RectangleF(198, sy, 182, 18), _sfClip);
                    g.DrawString(sq.Reward, _subFont, sqBrush, new System.Drawing.RectangleF(384, sy, Width - 398, 18), _sfClip);
                    sy += 20;
                }
            }

            // 4. Immediately After (2-Line Lookahead Box)
            int ly = Height - 58;
            g.FillRectangle(_subPanelBrush, 12, ly, Width - 24, 46);
            DrawTacticalCorners(g, 12, ly, Width - 24, 46, 10);
            var timedBrush = GetSeverityBrush(nav.NextTimedSeverity);
            g.DrawString($"UP NEXT (ARC): {nav.NextStageLabel}", _subFont, _textBrush, new System.Drawing.RectangleF(22, ly + 6, Width - 44, 17), _sfClip);
            g.DrawString($"NEXT TIMED DLC: {nav.NextTimedDlcLabel}", _subFont, timedBrush, new System.Drawing.RectangleF(22, ly + 24, Width - 44, 17), _sfClip);
            return;
        }

        // Expanded Tactical Briefing Mode
        g.FillRectangle(_panelBrush, 12, 30, Width - 24, 52);
        DrawTacticalCorners(g, 12, 30, Width - 24, 52, 12);
        if (top != null)
        {
            var sevBrush = GetSeverityBrush(top.Severity);
            g.FillRectangle(sevBrush, 20, 38, 4, 36);
            g.DrawString($"PRIORITY: {top.Title}  ({top.CountdownLabel})", _mainFont, sevBrush, new System.Drawing.RectangleF(30, 36, Width - 48, 20), _sfClip);
            g.DrawString($"Target: {top.TargetSystem}  |  {top.RepCheckLabel}  |  {top.TravelBufferLabel}", _subFont, _textBrush, new System.Drawing.RectangleF(30, 57, Width - 48, 18), _sfClip);
        }
        else
        {
            g.DrawString("All time-gated DLC windows are currently clear or completed.", _mainFont, _textBrush, new System.Drawing.RectangleF(24, 46, Width - 44, 20), _sfClip);
        }

        int y = 92;
        g.DrawString("UPCOMING & ACTIVE TIME-GATED DLC WINDOWS", _titleFont, _accentBrush, 14, y);
        y += 20;
        foreach (var item in items.Take(6))
        {
            var sb = GetSeverityBrush(item.Severity);
            g.FillRectangle(sb, 14, y + 1, 4, 12);
            g.DrawString(item.Title, _subFont, _textBrush, new System.Drawing.RectangleF(24, y, 186, 20), _sfClip);
            g.DrawString(item.CountdownLabel, _subFont, sb, new System.Drawing.RectangleF(214, y, 108, 20), _sfClip);
            g.DrawString($"{item.TargetSystem} ({item.RepCheckLabel})", _subFont, _mutedBrush, new System.Drawing.RectangleF(326, y, Width - 340, 20), _sfClip);
            y += 25;
        }

        string tracked = snap?.CampaignProgress?.TrackedObjective ?? "";
        string footer = !string.IsNullOrWhiteSpace(tracked)
            ? $"Here: {nav.CurrentLocation}  |  Tracked: {tracked}"
            : $"Here: {nav.CurrentLocation}  |  Story: {nav.DoneCount}/{nav.TotalCount} Done";
        g.DrawString(footer, _subFont, _mutedBrush, new System.Drawing.RectangleF(14, Height - 24, Width - 28, 18), _sfClip);
    }

    private System.Drawing.SolidBrush GetSeverityBrush(string severity) => severity switch
    {
        "urgent" => _urgentBrush,
        "warn" => _warnBrush,
        "info" => _infoBrush,
        _ => _okBrush
    };
}

// =========================================================================
// Bay9 v1.3.0 Phase 2: Per-Asset Mod Conflict Inspector, modlist.json
// Hygiene Engine, Installed DLC 1-9 Detector, and Passive Perf Monitor
// =========================================================================

internal sealed class ModConflictScanRequest
{
    public string Revision { get; set; } = "";
    public string GameDir { get; set; } = "";
    public string ModsDir { get; set; } = "";
    public string ExtraModsDir { get; set; } = "";
}

internal sealed class ModlistEditItem
{
    public string ModKey { get; set; } = "";
    public bool Enabled { get; set; }
    public int LoadOrder { get; set; }
}

internal sealed class ModlistApplyRequest
{
    public string Revision { get; set; } = "";
    public string ModsDir { get; set; } = "";
    public string ExtraModsDir { get; set; } = "";
    public string Action { get; set; } = "update_mods"; // prune_ghosts, materialize_defaults, update_mods
    public List<ModlistEditItem> Edits { get; set; } = new();
}

internal sealed class ModConflictPairDto
{
    public string OtherModKey { get; set; } = "";
    public string OtherDisplayName { get; set; } = "";
    public int OtherEffectiveOrder { get; set; }
    public int AssetCount { get; set; }
    public List<string> Assets { get; set; } = new();
    public string RiskLevel { get; set; } = "ok"; // high, warn, ok
    public string Note { get; set; } = "";
}

internal sealed class ModConflictEntryDto
{
    public string ModKey { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Author { get; set; } = "";
    public string Version { get; set; } = "";
    public bool Enabled { get; set; }
    public bool ExistsOnDisk { get; set; }
    public bool RegisteredInModlist { get; set; }
    public int ModlistOrder { get; set; }
    public int AuthorDefaultOrder { get; set; }
    public int EffectiveOrder { get; set; }
    public bool ImplicitZeroDrift { get; set; }
    public int PakCount { get; set; }
    public int AssetCount { get; set; }
    public bool IsFullyShadowed { get; set; }
    public string RiskLevel { get; set; } = "ok"; // high, warn, ok
    public List<ModConflictPairDto> OverriddenBy { get; set; } = new();
    public List<ModConflictPairDto> Overriding { get; set; } = new();
    public string ScanError { get; set; } = "";
}

internal sealed class ModHygieneDto
{
    public int TotalEntries { get; set; }
    public int EnabledCount { get; set; }
    public int DisabledCount { get; set; }
    public int ConflictModCount { get; set; }
    public int TotalAssetCollisions { get; set; }
    public List<string> GhostEntries { get; set; } = new();
    public List<string> UnregisteredFolders { get; set; } = new();
    public List<string> ImplicitZeroMods { get; set; } = new();
    public List<string> ShadowedMods { get; set; } = new();
    public bool ModOptionsBelowYaml { get; set; }
    public int ModOptionsOrder { get; set; }
    public int YamlOrder { get; set; }
    public bool HasBackup { get; set; }
    public bool Mw5Running { get; set; }
    public List<string> Findings { get; set; } = new();
}

internal static class ModConflictService
{
    private const string ZeroAesKey = "0x0000000000000000000000000000000000000000000000000000000000000000";
    // Issue/bug is: concurrent /api/mods/conflicts/scan and /api/mods/modlist/apply calls could race on modlist.json or .pak handles.
    // Solution is: serialize all ModConflictService file operations under a dedicated ModOpsLock.
    private static readonly object ModOpsLock = new();

    private static bool IsSafeModKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return false;
        if (key.Contains("..", StringComparison.Ordinal)) return false;
        if (key.IndexOfAny(new[] { '/', '\\', ':' }) >= 0) return false;
        return true;
    }

    private static string? ResolveContainedChildDir(string rootDir, string childKey)
    {
        if (!IsSafeModKey(childKey) || string.IsNullOrWhiteSpace(rootDir) || !Directory.Exists(rootDir)) return null;
        string fullRoot = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string candidate = Path.GetFullPath(Path.Combine(fullRoot, childKey));
        if (!candidate.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) return null;
        return Directory.Exists(candidate) ? candidate : null;
    }

    private static readonly string[] CriticalBlueprintTokens =
    {
        "TravelPlanner.uasset",
        "MechManagementScreen.uasset",
        "MWGameInstance",
        "MWPlayerController",
        "HUD_CrossHair.uasset",
        "BattleGridWidget.uasset"
    };

    private static string ResolveModsDir(string? requested)
    {
        if (!string.IsNullOrWhiteSpace(requested) && Directory.Exists(requested))
            return Path.GetFullPath(requested.Trim());

        string[] candidates =
        {
            @"C:\Program Files (x86)\Steam\steamapps\common\MechWarrior 5 Mercenaries\MW5Mercs\Mods",
            @"C:\Program Files\Epic Games\MW5Mercs\MW5Mercs\Mods",
            @"D:\SteamLibrary\steamapps\common\MechWarrior 5 Mercenaries\MW5Mercs\Mods",
            @"E:\SteamLibrary\steamapps\common\MechWarrior 5 Mercenaries\MW5Mercs\Mods"
        };
        foreach (string c in candidates)
        {
            if (Directory.Exists(c)) return c;
        }
        return requested?.Trim() ?? "";
    }

    private static string ResolveModlistPath(string modsDir)
    {
        string fullMods = Path.GetFullPath(modsDir);
        string candidate = Path.GetFullPath(Path.Combine(fullMods, "modlist.json"));
        // Issue/bug is: untrusted modsDir inputs could traverse outside the Mods folder when writing modlist.json.
        // Solution is: verify canonical path containment with Path.GetFullPath before any read or write.
        if (!candidate.StartsWith(fullMods, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Resolved modlist.json path escaped Mods directory.");
        return candidate;
    }

    // Issue/bug is: stripping everything before /Content/ collapsed plugin-private /Plugins/<Mod>/Content/ paths into /Game/ and caused false-positive conflicts.
    // Solution is: map /Plugins/<PluginName>/Content/ to /<PluginName>/ and only map MW5Mercs/Content/ (or root Content/) to /Game/.
    private static string NormalizeAssetPath(string rawPath)
    {
        string norm = rawPath.Replace('\\', '/').TrimStart('/');
        int plugIdx = norm.IndexOf("Plugins/", StringComparison.OrdinalIgnoreCase);
        if (plugIdx >= 0)
        {
            string afterPlug = norm.Substring(plugIdx + "Plugins/".Length);
            int cIdx = afterPlug.IndexOf("/Content/", StringComparison.OrdinalIgnoreCase);
            if (cIdx > 0)
            {
                string pluginName = afterPlug.Substring(0, cIdx).Trim('/');
                string rel = afterPlug.Substring(cIdx + "/Content/".Length).TrimStart('/');
                return "/" + pluginName + "/" + rel;
            }
        }
        int mwContentIdx = norm.IndexOf("MW5Mercs/Content/", StringComparison.OrdinalIgnoreCase);
        if (mwContentIdx >= 0)
        {
            return "/Game/" + norm.Substring(mwContentIdx + "MW5Mercs/Content/".Length).TrimStart('/');
        }
        if (norm.StartsWith("Content/", StringComparison.OrdinalIgnoreCase))
        {
            return "/Game/" + norm.Substring("Content/".Length).TrimStart('/');
        }
        return "/" + norm;
    }

    // Issue/bug is: reading .pak files via full package deserialization is slow for load-order conflict inspection.
    // Solution is: open DefaultFileProvider per enabled mod folder and read only the .uasset index keys without calling LoadPackage.
    public static object Scan(ModConflictScanRequest req)
    {
        lock (ModOpsLock)
        {
            return ScanCoreLocked(req);
        }
    }

    private static object ScanCoreLocked(ModConflictScanRequest req)
    {
        string modsDir = ResolveModsDir(req.ModsDir);
        if (string.IsNullOrWhiteSpace(modsDir) || !Directory.Exists(modsDir))
        {
            return new { ok = false, error = "MW5 Mods directory not found. Set your Mods folder in Step 1 first.", modsDir };
        }

        string modlistPath = ResolveModlistPath(modsDir);
        string backupPath = modlistPath + ".bay9_backup";
        bool hasModlist = File.Exists(modlistPath);
        JObject modlistJson = new();
        string revision = EngineIniService.RevisionOf(modlistPath);
        JObject modStatus = new();
        if (hasModlist)
        {
            try
            {
                modlistJson = JObject.Parse(File.ReadAllText(modlistPath, Encoding.UTF8));
                modStatus = modlistJson["modStatus"] as JObject ?? new JObject();
            }
            catch (Exception ex)
            {
                return new { ok = false, error = "Failed to parse modlist.json: " + ex.Message, modsDir, modlistPath };
            }
        }

        // Issue/bug is: CollectFolders and the main loop previously walked *.pak files twice per mod folder.
        // Solution is: cache each mod folder path and its .pak count in a single pass during CollectFolders.
        var diskFolders = new Dictionary<string, (string Path, int PakCount)>(StringComparer.OrdinalIgnoreCase);
        void CollectFolders(string? rootDir)
        {
            if (string.IsNullOrWhiteSpace(rootDir) || !Directory.Exists(rootDir)) return;
            foreach (string sub in Directory.GetDirectories(rootDir))
            {
                string folderName = Path.GetFileName(sub);
                if (string.IsNullOrWhiteSpace(folderName) || folderName.StartsWith(".")) continue;
                int paks = 0;
                try { paks = Directory.EnumerateFiles(sub, "*.pak", SearchOption.AllDirectories).Count(); } catch { }
                bool looksLikeMod = paks > 0 || File.Exists(Path.Combine(sub, "mod.json"));
                if (looksLikeMod && !diskFolders.ContainsKey(folderName))
                {
                    diskFolders[folderName] = (sub, paks);
                }
            }
        }
        CollectFolders(modsDir);
        CollectFolders(req.ExtraModsDir);

        var allKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var prop in modStatus.Properties()) allKeys.Add(prop.Name);
        foreach (var key in diskFolders.Keys) allKeys.Add(key);

        var entries = new Dictionary<string, ModConflictEntryDto>(StringComparer.OrdinalIgnoreCase);
        var modAssets = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var assetToMods = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (string key in allKeys)
        {
            bool inModlist = modStatus.TryGetValue(key, StringComparison.OrdinalIgnoreCase, out JToken? tok) && tok is JObject;
            var obj = inModlist ? (JObject)tok! : null;
            bool enabled = obj?["bEnabled"]?.Value<bool>() ?? false;
            int modlistOrder = obj?["defaultLoadOrder"]?.Value<int>() ?? 0;

            bool onDisk = diskFolders.TryGetValue(key, out var diskInfo);
            string? folderPath = onDisk ? diskInfo.Path : null;
            string displayName = key;
            string author = "";
            string version = "";
            int authorOrder = 0;
            int pakCount = onDisk ? diskInfo.PakCount : 0;
            string scanError = "";

            if (onDisk && folderPath != null)
            {
                string modJsonPath = Path.Combine(folderPath, "mod.json");
                if (File.Exists(modJsonPath))
                {
                    try
                    {
                        var mj = JObject.Parse(File.ReadAllText(modJsonPath, Encoding.UTF8));
                        string? dn = mj["displayName"]?.Value<string>();
                        if (!string.IsNullOrWhiteSpace(dn)) displayName = dn.Trim();
                        author = mj["author"]?.Value<string>()?.Trim() ?? "";
                        version = mj["version"]?.Value<string>()?.Trim() ?? "";
                        authorOrder = mj["defaultLoadOrder"]?.Value<int>() ?? 0;
                    }
                    catch (Exception ex)
                    {
                        scanError = "mod.json parse error: " + ex.Message;
                    }
                }
            }

            int effectiveOrder = obj?["defaultLoadOrder"] != null ? modlistOrder : authorOrder;
            // Issue/bug is: an explicit zero priority was mistakenly eligible for bulk replacement.
            // Solution is: only materialize absent priorities on enabled mods, both in preview and on disk.
            bool implicitZero = enabled && inModlist && obj?["defaultLoadOrder"] == null && authorOrder > 0;

            var dto = new ModConflictEntryDto
            {
                ModKey = key,
                DisplayName = displayName,
                Author = author,
                Version = version,
                Enabled = enabled,
                ExistsOnDisk = onDisk,
                RegisteredInModlist = inModlist,
                ModlistOrder = modlistOrder,
                AuthorDefaultOrder = authorOrder,
                EffectiveOrder = effectiveOrder,
                ImplicitZeroDrift = implicitZero,
                PakCount = pakCount
            };
            entries[key] = dto;

            if (enabled && onDisk && folderPath != null && pakCount > 0)
            {
                var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    using var provider = new DefaultFileProvider(folderPath, SearchOption.AllDirectories, new VersionContainer(EGame.GAME_UE4_26), StringComparer.Ordinal);
                    provider.Initialize();
                    provider.SubmitKey(new FGuid(), new FAesKey(ZeroAesKey));
                    foreach (string k in provider.Files.Keys)
                    {
                        if (!k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase)) continue;
                        string norm = NormalizeAssetPath(k);
                        if (set.Add(norm))
                        {
                            if (!assetToMods.TryGetValue(norm, out var list))
                            {
                                list = new List<string>();
                                assetToMods[norm] = list;
                            }
                            list.Add(key);
                        }
                    }
                }
                catch (Exception ex)
                {
                    dto.ScanError = string.IsNullOrWhiteSpace(scanError) ? ("pak index error: " + ex.Message) : scanError;
                }
                if (string.IsNullOrWhiteSpace(dto.ScanError) && !string.IsNullOrWhiteSpace(scanError))
                    dto.ScanError = scanError;
                    if (set.Count==0 && string.IsNullOrEmpty(dto.ScanError)) dto.ScanError="No .uasset index was returned.";
                dto.AssetCount = set.Count;
                modAssets[key] = set;
            }
        }

        // Build pair-wise collision maps among enabled mods
        var overriddenByMap = new Dictionary<string, Dictionary<string, List<string>>>(StringComparer.OrdinalIgnoreCase);
        var overridingMap = new Dictionary<string, Dictionary<string, List<string>>>(StringComparer.OrdinalIgnoreCase);
        var overriddenAssetsPerMod = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var conflictingAssetsPerMod = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        int totalAssetCollisions = 0;

        foreach (var kv in assetToMods)
        {
            if (kv.Value.Count < 2) continue;
            totalAssetCollisions++;
            var ordered = kv.Value
                .OrderBy(k => entries[k].EffectiveOrder)
                .ThenBy(k => k, StringComparer.OrdinalIgnoreCase)
                .ToList();

            for (int i = 0; i < ordered.Count; i++)
            {
                string low = ordered[i];
                if (!conflictingAssetsPerMod.TryGetValue(low, out var cset))
                {
                    cset = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    conflictingAssetsPerMod[low] = cset;
                }
                cset.Add(kv.Key);

                for (int j = i + 1; j < ordered.Count; j++)
                {
                    string high = ordered[j];
                    if (!overriddenByMap.TryGetValue(low, out var byDict))
                    {
                        byDict = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                        overriddenByMap[low] = byDict;
                    }
                    if (!byDict.TryGetValue(high, out var byList))
                    {
                        byList = new List<string>();
                        byDict[high] = byList;
                    }
                    byList.Add(kv.Key);

                    if (!overridingMap.TryGetValue(high, out var ovDict))
                    {
                        ovDict = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                        overridingMap[high] = ovDict;
                    }
                    if (!ovDict.TryGetValue(low, out var ovList))
                    {
                        ovList = new List<string>();
                        ovDict[low] = ovList;
                    }
                    ovList.Add(kv.Key);

                    if (!overriddenAssetsPerMod.TryGetValue(low, out var oset))
                    {
                        oset = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        overriddenAssetsPerMod[low] = oset;
                    }
                    oset.Add(kv.Key);
                }
            }
        }

        string ClassifyPairRisk(string winnerKey, string loserKey, List<string> assets, out string note)
        {
            note = "";
            bool touchesCritical = assets.Any(a => CriticalBlueprintTokens.Any(t => a.Contains(t, StringComparison.OrdinalIgnoreCase)));
            if (loserKey.Equals("YetAnotherMechlab", StringComparison.OrdinalIgnoreCase) && touchesCritical)
            {
                note = "Overrides YetAnotherMechlab on a critical core blueprint.";
                return "high";
            }
            if (loserKey.Equals("vonHUD", StringComparison.OrdinalIgnoreCase) && touchesCritical)
            {
                note = "Overrides vonHUD core HUD widget.";
                return "high";
            }
            if (touchesCritical)
            {
                note = "Core UI/travel blueprint override.";
                return "warn";
            }
            return "ok";
        }

        var hygiene = new ModHygieneDto
        {
            TotalEntries = entries.Count,
            HasBackup = File.Exists(backupPath),
            Mw5Running = Mw5SaveService.IsMw5Running()
        };

        foreach (var dto in entries.Values)
        {
            if (dto.Enabled) hygiene.EnabledCount++; else hygiene.DisabledCount++;
            if (dto.RegisteredInModlist && !dto.ExistsOnDisk) hygiene.GhostEntries.Add(dto.ModKey);
            if (!dto.RegisteredInModlist && dto.ExistsOnDisk) hygiene.UnregisteredFolders.Add(dto.ModKey);
            if (dto.ImplicitZeroDrift) hygiene.ImplicitZeroMods.Add(dto.ModKey);

            if (overriddenByMap.TryGetValue(dto.ModKey, out var byDict))
            {
                foreach (var kv in byDict.OrderByDescending(x => entries[x.Key].EffectiveOrder))
                {
                    var winner = entries[kv.Key];
                    var sortedAssets = kv.Value.OrderBy(a => a, StringComparer.OrdinalIgnoreCase).ToList();
                    string r = ClassifyPairRisk(winner.ModKey, dto.ModKey, sortedAssets, out string note);
                    dto.OverriddenBy.Add(new ModConflictPairDto
                    {
                        OtherModKey = winner.ModKey,
                        OtherDisplayName = winner.DisplayName,
                        OtherEffectiveOrder = winner.EffectiveOrder,
                        AssetCount = sortedAssets.Count,
                        Assets = sortedAssets,
                        RiskLevel = r,
                        Note = note
                    });
                }
            }
            if (overridingMap.TryGetValue(dto.ModKey, out var ovDict))
            {
                foreach (var kv in ovDict.OrderBy(x => entries[x.Key].EffectiveOrder))
                {
                    var loser = entries[kv.Key];
                    var sortedAssets = kv.Value.OrderBy(a => a, StringComparer.OrdinalIgnoreCase).ToList();
                    string r = ClassifyPairRisk(dto.ModKey, loser.ModKey, sortedAssets, out string note);
                    dto.Overriding.Add(new ModConflictPairDto
                    {
                        OtherModKey = loser.ModKey,
                        OtherDisplayName = loser.DisplayName,
                        OtherEffectiveOrder = loser.EffectiveOrder,
                        AssetCount = sortedAssets.Count,
                        Assets = sortedAssets,
                        RiskLevel = r,
                        Note = note
                    });
                }
            }

            if (dto.OverriddenBy.Count > 0 || dto.Overriding.Count > 0) hygiene.ConflictModCount++;

            // Issue/bug is: comparing overridden count against conflicting-only count falsely marked large mods like YAW-CE (3 of 1,129 assets overridden) as 100% shadowed.
            // Solution is: flag IsFullyShadowed only when overridden assets cover 100% of the mod's total .uasset count.
            if (dto.Enabled && dto.AssetCount > 0 && dto.OverriddenBy.Count > 0 && dto.Overriding.Count == 0
                && overriddenAssetsPerMod.TryGetValue(dto.ModKey, out var oset)
                && oset.Count >= dto.AssetCount)
            {
                dto.IsFullyShadowed = true;
                hygiene.ShadowedMods.Add(dto.ModKey);
            }

            if (dto.Overriding.Any(p => p.RiskLevel == "high") || dto.OverriddenBy.Any(p => p.RiskLevel == "high"))
                dto.RiskLevel = "high";
            else if (dto.IsFullyShadowed || dto.Overriding.Any(p => p.RiskLevel == "warn") || dto.OverriddenBy.Any(p => p.RiskLevel == "warn"))
                dto.RiskLevel = "warn";
            else
                dto.RiskLevel = "ok";
        }

        hygiene.TotalAssetCollisions = totalAssetCollisions;
        if (entries.TryGetValue("ModOptions", out var mo) && mo.Enabled
            && entries.TryGetValue("YetAnotherMechlab", out var ym) && ym.Enabled)
        {
            hygiene.ModOptionsOrder = mo.EffectiveOrder;
            hygiene.YamlOrder = ym.EffectiveOrder;
            hygiene.ModOptionsBelowYaml = mo.EffectiveOrder < ym.EffectiveOrder;
        }

        if (hygiene.GhostEntries.Count > 0)
            hygiene.Findings.Add($"{hygiene.GhostEntries.Count} ghost entry(s) in modlist.json point to deleted mod folders.");
        if (hygiene.ImplicitZeroMods.Count > 0)
            hygiene.Findings.Add($"{hygiene.ImplicitZeroMods.Count} enabled mod(s) have no explicit priority and can use their author defaults.");
        if (hygiene.ShadowedMods.Count > 0)
            hygiene.Findings.Add($"{hygiene.ShadowedMods.Count} enabled mod(s) have 100% of their conflicting assets overridden by higher-priority mods.");
        if (hygiene.ModOptionsBelowYaml)
            hygiene.Findings.Add($"ModOptions (priority {hygiene.ModOptionsOrder}) loads below YetAnotherMechlab (priority {hygiene.YamlOrder}).");
        if (hygiene.UnregisteredFolders.Count > 0)
            hygiene.Findings.Add($"{hygiene.UnregisteredFolders.Count} mod folder(s) on disk are not listed in modlist.json.");
        var failures = entries.Values.Count(m=>!string.IsNullOrEmpty(m.ScanError));
        if (failures>0) hygiene.Findings.Add($"Partial scan: {failures} mod(s) could not be fully indexed.");
        if (entries.Values.Any(m=>m.OverriddenBy.Any(p=>p.OtherEffectiveOrder==m.EffectiveOrder)))
            hygiene.Findings.Add("Equal priority collisions: alphabetical order is an estimate. Verify in game.");
        if (hygiene.Findings.Count == 0)
            hygiene.Findings.Add("modlist.json hygiene is clean: zero ghost entries, no missing priorities, and valid framework ordering.");

        var sortedMods = entries.Values
            .OrderByDescending(m => m.Enabled)
            .ThenBy(m => m.EffectiveOrder)
            .ThenBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new
        {
            revision,
            ok = true,
            modsDir,
            modlistPath,
            hygiene,
            mods = sortedMods
        };
    }

    public static object ApplyModlistAction(ModlistApplyRequest req)
    {
        lock (ModOpsLock)
        {
            return ApplyModlistActionCoreLocked(req);
        }
    }

    private static object ApplyModlistActionCoreLocked(ModlistApplyRequest req)
    {
        if (Mw5SaveService.IsMw5Running())
        {
            return new { ok = false, error = "MechWarrior 5 is currently running. Close MW5 before editing modlist.json." };
        }
        string modsDir = ResolveModsDir(req.ModsDir);
        if (string.IsNullOrWhiteSpace(modsDir) || !Directory.Exists(modsDir))
        {
            return new { ok = false, error = "MW5 Mods directory not found." };
        }
        string modlistPath = ResolveModlistPath(modsDir);
        if (!File.Exists(modlistPath))
        {
            return new { ok = false, error = "modlist.json not found in " + modsDir };
        }

        // Issue/bug is: a scan could become stale while edits were being reviewed.
        // Solution is: reject changed modlists before backup and staged replacement.
        if (EngineIniService.RevisionOf(modlistPath)!=req.Revision) return new { ok=false, error="Mod list changed. Scan again." };
        string backupPath = modlistPath + ".bay9_backup";
        bool backupCreated = false;
        var root = JObject.Parse(File.ReadAllText(modlistPath, Encoding.UTF8));
        // Issue/bug is: assigning a parented token back to its root can detach the edit target.
        // Solution is: mutate the attached object directly and reject unsupported schemas.
        if (root["modStatus"] is not JObject modStatus)
            throw new InvalidDataException("Invalid modStatus. Original preserved.");
        int changed = 0;

        // Issue/bug is: Prune Ghosts and Materialize Defaults only checked ModsDir and could misclassify Steam Workshop mods in ExtraModsDir as ghosts.
        // Solution is: check both ModsDir and ExtraModsDir when verifying folder existence and reading mod.json defaults.
        string? FindModFolder(string modKey)
        {
            return ResolveContainedChildDir(modsDir, modKey)
                ?? ResolveContainedChildDir(req.ExtraModsDir, modKey);
        }

        if (req.Action.Equals("prune_ghosts", StringComparison.OrdinalIgnoreCase))
        {
            var toRemove = new List<string>();
            foreach (var prop in modStatus.Properties())
            {
                if (FindModFolder(prop.Name) == null)
                    toRemove.Add(prop.Name);
            }
            foreach (string k in toRemove)
            {
                modStatus.Remove(k);
                changed++;
            }
        }
        else if (req.Action.Equals("materialize_defaults", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var prop in modStatus.Properties())
            {
                if (prop.Value is not JObject obj) continue;
                if (obj["defaultLoadOrder"] != null || obj["bEnabled"]?.Value<bool>() != true) continue;
                string? folder = FindModFolder(prop.Name);
                if (folder == null) continue;
                string mjPath = Path.Combine(folder, "mod.json");
                if (!File.Exists(mjPath)) continue;
                try
                {
                    var mj = JObject.Parse(File.ReadAllText(mjPath, Encoding.UTF8));
                    int authorOrder = mj["defaultLoadOrder"]?.Value<int>() ?? 0;
                    if (authorOrder > 0)
                    {
                        obj["defaultLoadOrder"] = authorOrder;
                        changed++;
                    }
                }
                catch { }
            }
        }
        else if (req.Action.Equals("update_mods", StringComparison.OrdinalIgnoreCase) && req.Edits != null)
        {
            foreach (var edit in req.Edits)
            {
                if (!IsSafeModKey(edit.ModKey)) continue;
                if (modStatus.TryGetValue(edit.ModKey, StringComparison.OrdinalIgnoreCase, out JToken? tok) && tok is JObject obj)
                {
                    obj["bEnabled"] = edit.Enabled;
                    obj["defaultLoadOrder"] = Math.Clamp(edit.LoadOrder, 0, 9999);
                    changed++;
                }
                else
                {
                    modStatus[edit.ModKey] = new JObject
                    {
                        ["bEnabled"] = edit.Enabled,
                        ["defaultLoadOrder"] = Math.Clamp(edit.LoadOrder, 0, 9999)
                    };
                    changed++;
                }
            }
        }

        if (changed == 0) return new { ok = false, error = "No applicable modlist changes." };
        // Issue/bug is: rejected or empty updates could still create a first backup.
        // Solution is: stage an exact snapshot only for a valid change on the reviewed revision.
        if (!File.Exists(backupPath))
        {
            byte[] snapshot = File.ReadAllBytes(modlistPath);
            if (Mw5SaveService.Digest(snapshot) != req.Revision) return new { ok=false, error="Mod list changed. Scan again." };
            Mw5SaveService.StageReplace(backupPath,snapshot,null,true);
            backupCreated = true;
        }
        Mw5SaveService.StageReplace(modlistPath,Encoding.UTF8.GetBytes(root.ToString(Formatting.Indented)+Environment.NewLine),req.Revision);

        return new
        {
            ok = true,
            action = req.Action,
            changed,
            backupCreated,
            backupPath
        };
    }

    public static object RestoreBackup(ModConflictScanRequest req)
    {
        lock (ModOpsLock)
        {
            return RestoreBackupCoreLocked(req);
        }
    }

    private static object RestoreBackupCoreLocked(ModConflictScanRequest req)
    {
        if (Mw5SaveService.IsMw5Running())
        {
            return new { ok = false, error = "Close MechWarrior 5 before restoring modlist.json." };
        }
        string modsDir = ResolveModsDir(req.ModsDir);
        if (string.IsNullOrWhiteSpace(modsDir) || !Directory.Exists(modsDir))
        {
            return new { ok = false, error = "MW5 Mods directory not found." };
        }
        string modlistPath = ResolveModlistPath(modsDir);
        string backupPath = modlistPath + ".bay9_backup";
        if (!File.Exists(backupPath))
        {
            return new { ok = false, error = "No modlist.json.bay9_backup found." };
        }
        var restoreBytes = File.ReadAllBytes(backupPath);
        if (JObject.Parse(Encoding.UTF8.GetString(restoreBytes).TrimStart((char)0xfeff))["modStatus"] is not JObject)
            throw new InvalidDataException("Invalid mod backup.");
        Mw5SaveService.StageReplace(modlistPath,restoreBytes,req.Revision);
        return new { ok = true, restoredPath = modlistPath };
    }

    public static object DetectInstalledDlcs(string? gameDir)
    {
        var detected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string dir = gameDir?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
        {
            string[] candidates =
            {
                @"C:\Program Files (x86)\Steam\steamapps\common\MechWarrior 5 Mercenaries",
                @"C:\Program Files\Epic Games\MW5Mercs",
                @"D:\SteamLibrary\steamapps\common\MechWarrior 5 Mercenaries",
                @"E:\SteamLibrary\steamapps\common\MechWarrior 5 Mercenaries"
            };
            dir = candidates.FirstOrDefault(Directory.Exists) ?? "";
        }

        if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
        {
            try
            {
                var dlcRegex = new Regex(@"(?:^|[\\/_\-])DLC([1-9])(?:$|[\\/_\-\.])", RegexOptions.IgnoreCase);
                string paksDir = Path.Combine(dir, "MW5Mercs", "Content", "Paks");
                string searchRoot = Directory.Exists(paksDir) ? paksDir : dir;
                foreach (string file in Directory.EnumerateFiles(searchRoot, "*DLC*.pak", SearchOption.AllDirectories))
                {
                    var m = dlcRegex.Match(Path.GetFileName(file));
                    if (m.Success) detected.Add("dlc" + m.Groups[1].Value);
                }
                string[] subRoots = { Path.Combine(dir, "MW5Mercs", "Plugins"), Path.Combine(dir, "MW5Mercs", "Content") };
                foreach (string sr in subRoots)
                {
                    if (!Directory.Exists(sr)) continue;
                    foreach (string sub in Directory.EnumerateDirectories(sr))
                    {
                        string name = Path.GetFileName(sub);
                        var m = dlcRegex.Match(name);
                        if (m.Success) detected.Add("dlc" + m.Groups[1].Value);
                    }
                }
            }
            catch { }
        }

        return new
        {
            ok = true,
            gameDir = dir,
            detectedDlcs = detected.OrderBy(x => x).ToList()
        };
    }
}

internal static class PerfMonitorService
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct PERF_MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref PERF_MEMORYSTATUSEX lpBuffer);

    // Issue/bug is: heavily modded UE4.26 MW5 sessions can hit Windows commit-charge ceilings silently before crashing.
    // Solution is: expose an on-demand, zero-background-overhead memory and MW5 process snapshot via GlobalMemoryStatusEx.
    public static object GetSnapshot()
    {
        long ramTotalMb = 0, ramUsedMb = 0, commitLimitMb = 0, commitUsedMb = 0;
        int ramPct = 0, commitPct = 0;

        try
        {
            var ms = new PERF_MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<PERF_MEMORYSTATUSEX>() };
            if (GlobalMemoryStatusEx(ref ms))
            {
                ramTotalMb = (long)(ms.ullTotalPhys / (1024UL * 1024UL));
                long ramAvailMb = (long)(ms.ullAvailPhys / (1024UL * 1024UL));
                ramUsedMb = Math.Max(0, ramTotalMb - ramAvailMb);
                ramPct = ramTotalMb > 0 ? (int)Math.Round(ramUsedMb * 100.0 / ramTotalMb) : 0;

                commitLimitMb = (long)(ms.ullTotalPageFile / (1024UL * 1024UL));
                long commitAvailMb = (long)(ms.ullAvailPageFile / (1024UL * 1024UL));
                commitUsedMb = Math.Max(0, commitLimitMb - commitAvailMb);
                commitPct = commitLimitMb > 0 ? (int)Math.Round(commitUsedMb * 100.0 / commitLimitMb) : 0;
            }
        }
        catch { }

        bool mw5Running = false;
        int mw5Pid = 0;
        long mw5WorkingSetMb = 0;
        long mw5PrivateMb = 0;

        try
        {
            var procs = Process.GetProcessesByName("MechWarrior-Win64-Shipping");
            try
            {
                if (procs.Length > 0)
                {
                    Process? primary = null;
                    long maxWs = -1;
                    foreach (var cand in procs)
                    {
                        try
                        {
                            long ws = cand.WorkingSet64;
                            if (ws > maxWs) { maxWs = ws; primary = cand; }
                        }
                        catch { }
                    }
                    if (primary != null)
                    {
                        mw5Running = true;
                        mw5Pid = primary.Id;
                        mw5WorkingSetMb = primary.WorkingSet64 / (1024L * 1024L);
                        mw5PrivateMb = primary.PrivateMemorySize64 / (1024L * 1024L);
                    }
                }
            }
            finally
            {
                foreach (var p in procs)
                {
                    try { p.Dispose(); } catch { }
                }
            }
        }
        catch { }

        return new
        {
            ok = true,
            ramUsedMb,
            ramTotalMb,
            ramPct,
            commitUsedMb,
            commitLimitMb,
            commitPct,
            mw5Running,
            mw5Pid,
            mw5WorkingSetMb,
            mw5PrivateMb
        };
    }
}
internal static class PortraitThumbnailService
{
    // Issue/bug is: CUE4Parse 1.1.1 stores UTexture2D.PlatformData, FTexturePlatformData.Mips/PixelFormat, FTexture2DMipMap.SizeX/SizeY/BulkData, and FByteBulkData.Data as public fields rather than properties, causing GetProperty() reflection to return null and every portrait thumbnail to fail with 204; additionally, linked MWPortraitAsset textures were only searched in the same mod folder and empty gameDir/modsDir parameters did not fall back to auto-detected MW5 paths.
    // Solution is: read both properties and fields via GetMemberValue(), resolve linked MWPortraitAsset Texture2D paths across all priority-ordered mod and Base Game directories (including modded /PluginName/ mounts and texture-only portrait packs), fall back to auto-detected MW5/catalog paths when query params are blank, and decode BGRA8/RGBA8/DXT1/DXT3/DXT5/G8 into cached PNGs.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object RenderLock = new();
    private const int MaxCacheEntries = 512;

    private static string _indexedRootKey = "";
    private static List<(string Dir, string PackName, List<string> PortraitKeys)> _dirIndex = new();

    private static bool IsSafeFolderKey(string key) =>
        !string.IsNullOrWhiteSpace(key)
        && key != "." && key != ".."
        && !key.Contains('/') && !key.Contains('\\')
        && !key.Contains(':')
        && Path.GetFileName(key) == key;

    private static object? GetMemberValue(object? obj, string name)
    {
        if (obj == null) return null;
        var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.IgnoreCase;
        for (var t = obj.GetType(); t != null; t = t.BaseType)
        {
            var prop = t.GetProperty(name, flags);
            if (prop != null && prop.GetIndexParameters().Length == 0)
            {
                try { return prop.GetValue(obj); } catch { }
            }
            var field = t.GetField(name, flags);
            if (field != null)
            {
                try { return field.GetValue(obj); } catch { }
            }
        }
        return null;
    }

    public static byte[]? GetOrRenderPng(string id, string sourceMod, string texturePath, string assetPath, string gameDir, string modsDir, string extraModsDir)
    {
        if (string.IsNullOrWhiteSpace(id) && string.IsNullOrWhiteSpace(texturePath) && string.IsNullOrWhiteSpace(assetPath))
            return null;

        string key = $"{id}|{sourceMod}|{texturePath}|{assetPath}";


        lock (RenderLock)
        {


            byte[]? png = null;
            try
            {
                var (effGame, effMods, effExtra) = ResolveEffectiveRoots(gameDir, modsDir, extraModsDir);
                EnsureDirectoryIndex(effGame, effMods, effExtra);
                if (Cache.TryGetValue(key, out var cached)) return cached.Length > 0 ? cached : null;
                var targetPaths = BuildCandidateTexturePaths(id, texturePath, assetPath);

                // First check priority-ordered directories whose cached index contains a matching portrait or texture key
                foreach (var entry in _dirIndex)
                {
                    string? matchedKey = FindMatchingKey(entry.PortraitKeys, targetPaths);
                    if (matchedKey == null) continue;
                    png = TryDecodeKeyFromDirectory(entry.Dir, matchedKey, targetPaths);
                    if (png != null && png.Length > 0) break;
                }

                // Fallback: if sourceMod was not matched in _dirIndex, check it directly once
                if (png == null && !string.IsNullOrWhiteSpace(sourceMod) && !sourceMod.Equals("Base Game", StringComparison.OrdinalIgnoreCase) && IsSafeFolderKey(sourceMod))
                {
                    string normMods = ResolveModsDir(effGame, effMods);
                    var extraDirs = new List<string>();
                    if (!string.IsNullOrWhiteSpace(normMods)) extraDirs.Add(Path.Combine(normMods, sourceMod));
                    if (!string.IsNullOrWhiteSpace(effExtra)) extraDirs.Add(Path.Combine(effExtra.Trim().Trim('"'), sourceMod));
                    foreach (string d in extraDirs)
                    {
                        if (!Directory.Exists(d) || !_dirIndex.Any(e=>e.Dir.Equals(Path.GetFullPath(d),StringComparison.OrdinalIgnoreCase))) continue;
                        png = TryDecodeDirectFromDirectory(d, targetPaths);
                        if (png != null && png.Length > 0) break;
                    }
                }
            }
            catch
            {
                png = null;
            }

            if (Cache.Count >= MaxCacheEntries) Cache.Clear();
            // Only cache misses when we actually had indexed pak directories so a later path scan can succeed cleanly
            if (png != null && png.Length > 0) Cache[key] = png;
            else if (_dirIndex.Count > 0) Cache[key] = Array.Empty<byte>();
            return png;
        }
    }

    internal static (string GameDir, string ModsDir, string ExtraModsDir) ResolveEffectiveRoots(string gameDir, string modsDir, string extraModsDir)
    {
        string g = string.IsNullOrWhiteSpace(gameDir) ? "" : gameDir.Trim().Trim('"');
        string m = string.IsNullOrWhiteSpace(modsDir) ? "" : modsDir.Trim().Trim('"');
        string e = string.IsNullOrWhiteSpace(extraModsDir) ? "" : extraModsDir.Trim().Trim('"');

        if (string.IsNullOrWhiteSpace(g) || string.IsNullOrWhiteSpace(m))
        {
            // Try saved mw5_catalog.json metadata first
            try
            {
                string catPath = Path.Combine(AppContext.BaseDirectory, "mw5_catalog.json");
                if (File.Exists(catPath))
                {
                    using var sr = new StreamReader(catPath, Encoding.UTF8);
                    char[] buf = new char[4096];
                    int read = sr.Read(buf, 0, buf.Length);
                    string head = new string(buf, 0, read);
                    if (string.IsNullOrWhiteSpace(g))
                    {
                        var mg = System.Text.RegularExpressions.Regex.Match(head, "\"(?:gameDir|mw5Root)\"\\s*:\\s*\"([^\"]+)\"");
                        if (mg.Success) g = System.Text.RegularExpressions.Regex.Unescape(mg.Groups[1].Value);
                    }
                    if (string.IsNullOrWhiteSpace(m))
                    {
                        var mm = System.Text.RegularExpressions.Regex.Match(head, "\"modsDir\"\\s*:\\s*\"([^\"]+)\"");
                        if (mm.Success) m = System.Text.RegularExpressions.Regex.Unescape(mm.Groups[1].Value);
                    }
                }
            }
            catch { }
        }

        if (string.IsNullOrWhiteSpace(g))
        {
            string[] commonRoots =
            {
                @"C:\Program Files (x86)\Steam\steamapps\common\MechWarrior 5 Mercenaries",
                @"D:\SteamLibrary\steamapps\common\MechWarrior 5 Mercenaries",
                @"E:\SteamLibrary\steamapps\common\MechWarrior 5 Mercenaries",
                @"C:\Program Files\Epic Games\MW5Mercs",
                @"D:\Epic Games\MW5Mercs",
                @"C:\GOG Games\MechWarrior 5 Mercenaries"
            };
            foreach (string cand in commonRoots)
            {
                if (Directory.Exists(cand)) { g = cand; break; }
            }
        }
        return (g, m, e);
    }

    private static string ResolveModsDir(string gameDir, string modsDir)
    {
        string normGame = string.IsNullOrWhiteSpace(gameDir) ? "" : gameDir.Trim().Trim('"');
        string normMods = string.IsNullOrWhiteSpace(modsDir)
            ? (string.IsNullOrWhiteSpace(normGame) ? "" : Path.Combine(normGame, "MW5Mercs", "Mods"))
            : modsDir.Trim().Trim('"');
        if (!Directory.Exists(normMods) && !string.IsNullOrWhiteSpace(normGame))
        {
            string alt = Path.Combine(normGame, "Mods");
            if (Directory.Exists(alt)) normMods = alt;
        }
        return normMods;
    }

    internal static string ResolvePackDisplayName(string dir)
    {
        string norm = dir.Replace('/', '\\').TrimEnd('\\');
        if (norm.EndsWith(@"\Content\Paks", StringComparison.OrdinalIgnoreCase)) return "Base Game";
        string folderName = Path.GetFileName(norm) ?? "Unknown Pack";
        try
        {
            string modJson = Path.Combine(dir, "mod.json");
            if (File.Exists(modJson))
            {
                var jo = JObject.Parse(File.ReadAllText(modJson, Encoding.UTF8));
                string dn = (jo["displayName"]?.Value<string>() ?? "").Trim();
                if (!string.IsNullOrWhiteSpace(dn)) return dn;
            }
        }
        catch { }
        return folderName;
    }

    private static bool IsLikelyNonPortraitNoise(string keyPath, string fileName)
    {
        string low = keyPath.Replace('\\', '/').ToLowerInvariant();
        string fn = fileName.ToLowerInvariant();
        if (fn.StartsWith("bp_") || fn.StartsWith("wbp_") || fn.StartsWith("w_") || fn.StartsWith("dt_")
            || fn.StartsWith("mi_") || fn.StartsWith("m_") || fn.StartsWith("sm_") || fn.StartsWith("sk_")
            || fn.StartsWith("sfx_") || fn.StartsWith("vo_") || fn.StartsWith("anim_") || fn.StartsWith("am_"))
            return true;
        string[] badSubs =
        {
            "/materials/", "/material", "/widgets/", "/audio/", "/sound", "/sfx/", "/meshes/", "/animations/",
            "/fonts/", "/vfx/", "/fx/", "/particles/", "/blueprints/", "/datatables/", "/curves/",
            "_mat", "_mi", "_inst", "_mask", "_frame", "_border", "_shadow", "_normal", "_orm", "_rough", "_spec",
            "background", "cursor", "button", "emblem", "banner", "logo", "decal", "skeleton", "montage", "soundcue"
        };
        foreach (string b in badSubs)
        {
            if (low.Contains(b, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    public static object ListAvailablePortraits(string gameDir, string modsDir, string extraModsDir, bool forceRefresh = false)
    {
        // Issue/bug is: the Pilot Portrait Picker only showed portraits from the save file or a prior Full Scan, hiding installed portrait packs and their full portrait lists.
        // Solution is: scan the cached priority-ordered .pak portrait index directly via /api/portrait/list, returning every pack that contains portraits and all deduplicated portrait entries per pack.
        lock (RenderLock)
        {
            var (effGame, effMods, effExtra) = ResolveEffectiveRoots(gameDir, modsDir, extraModsDir);
            if (forceRefresh) { _indexedRootKey = ""; _dirIndex.Clear(); Cache.Clear(); }
            EnsureDirectoryIndex(effGame, effMods, effExtra);

            var packCounts = new List<object>();
            var portraits = new List<object>();

            foreach (var entry in _dirIndex)
            {
                bool packNameIsPortrait = entry.PackName.Contains("portrait", StringComparison.OrdinalIgnoreCase)
                    || Path.GetFileName(entry.Dir.TrimEnd('\\', '/')).Contains("portrait", StringComparison.OrdinalIgnoreCase);

                var byId = new Dictionary<string, (string Id, string AssetPath, string TexturePath)>(StringComparer.OrdinalIgnoreCase);
                foreach (string k in entry.PortraitKeys)
                {
                    string fn = Path.GetFileNameWithoutExtension(k);
                    if (string.IsNullOrWhiteSpace(fn) || fn.Length < 2) continue;
                    if (IsLikelyNonPortraitNoise(k, fn)) continue;

                    string low = k.Replace('\\', '/').ToLowerInvariant();
                    bool pathLooksPortrait = packNameIsPortrait
                        || low.Contains("portrait", StringComparison.Ordinal)
                        || low.Contains("/pilotportraits", StringComparison.Ordinal)
                        || low.Contains("/ui/pilots/", StringComparison.Ordinal)
                        || low.Contains("/avatars/", StringComparison.Ordinal);
                    if (!pathLooksPortrait) continue;

                    bool isTexName = fn.StartsWith("T_", StringComparison.OrdinalIgnoreCase) && fn.Length > 3;
                    string canonicalId = isTexName ? fn[2..] : fn;
                    if (byId.TryGetValue(canonicalId, out var existing))
                    {
                        if (isTexName && string.IsNullOrEmpty(existing.TexturePath))
                            byId[canonicalId] = (existing.Id, existing.AssetPath, k);
                        else if (!isTexName)
                            byId[canonicalId] = (fn, k, string.IsNullOrEmpty(existing.TexturePath) ? existing.AssetPath : existing.TexturePath);
                    }
                    else
                    {
                        byId[canonicalId] = isTexName ? (fn, k, k) : (fn, k, "");
                    }
                }

                if (byId.Count == 0) continue;
                packCounts.Add(new { name = entry.PackName, count = byId.Count });
                foreach (var item in byId.Values.OrderBy(x => x.Id, StringComparer.OrdinalIgnoreCase))
                {
                    portraits.Add(new
                    {
                        id = item.Id,
                        displayName = item.Id,
                        sourceMod = entry.PackName,
                        assetPath = item.AssetPath,
                        texturePath = item.TexturePath
                    });
                }
            }

            return new { packs = packCounts, portraits };
        }
    }

    private static void EnsureDirectoryIndex(string gameDir, string modsDir, string extraModsDir)
    {
        string rootKey = $"{gameDir.Trim()}|{modsDir.Trim()}|{extraModsDir.Trim()}";
        // Issue/bug is: edits to modlist.json left previous thumbnails in memory.
        // Solution is: refresh the priority index before returning a cached image.
        var listPath = Path.Combine(ResolveModsDir(gameDir,modsDir),"modlist.json");
        rootKey += "|" + File.GetLastWriteTimeUtc(listPath).Ticks;
        if (_indexedRootKey.Equals(rootKey, StringComparison.OrdinalIgnoreCase) && _dirIndex.Count > 0) return;

        Cache.Clear();
        var dirs = BuildPrioritySearchDirs(gameDir, modsDir, extraModsDir);
        var built = new List<(string Dir, string PackName, List<string> PortraitKeys)>();
        foreach (string dir in dirs)
        {
            try
            {
                if (!Directory.EnumerateFiles(dir, "*.pak", SearchOption.AllDirectories).Any()) continue;
                string folderName = Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? "";
                bool isPortraitMod = folderName.Contains("portrait", StringComparison.OrdinalIgnoreCase)
                    || folderName.Contains("pilot", StringComparison.OrdinalIgnoreCase);

                using var provider = new DefaultFileProvider(dir, SearchOption.AllDirectories, new VersionContainer(EGame.GAME_UE4_26), StringComparer.Ordinal);
                provider.Initialize();
                provider.SubmitKey(new FGuid(), new FAesKey(new byte[32]));
                var keys = provider.Files.Keys
                    .Where(k => k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase)
                             && (isPortraitMod
                              || k.Contains("portrait", StringComparison.OrdinalIgnoreCase)
                              || k.Contains("/pilots/", StringComparison.OrdinalIgnoreCase)
                              || k.Contains("/pilot/", StringComparison.OrdinalIgnoreCase)
                              || k.Contains("/ui/pilot", StringComparison.OrdinalIgnoreCase)
                              || k.Contains("/avatar", StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                if (keys.Count > 0) built.Add((dir, ResolvePackDisplayName(dir), keys));
            }
            catch { }
        }
        _dirIndex = built;
        _indexedRootKey = rootKey;
    }

    internal static List<string> BuildPrioritySearchDirs(string gameDir, string modsDir, string extraModsDir)
    {
        var dirs = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var disabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void AddDir(string? d)
        {
            if (string.IsNullOrWhiteSpace(d)) return;
            try
            {
                string full = Path.GetFullPath(d.Trim().Trim('"'));
                if (disabled.Contains(Path.GetFileName(full))) return;
                if (Directory.Exists(full) && seen.Add(full)) dirs.Add(full);
            }
            catch { }
        }

        string normGame = string.IsNullOrWhiteSpace(gameDir) ? "" : gameDir.Trim().Trim('"');
        string normMods = ResolveModsDir(gameDir, modsDir);

        // 1. Enabled mods from modlist.json in descending load order (highest priority override wins, such as Portraits Redone)
        if (!string.IsNullOrWhiteSpace(normMods) && Directory.Exists(normMods))
        {
            string mlPath = Path.Combine(normMods, "modlist.json");
            if (File.Exists(mlPath))
            {
                try
                {
                    var root = JObject.Parse(File.ReadAllText(mlPath, Encoding.UTF8));
                    if (root["modStatus"] is JObject ms)
                    {
                        var ranked = new List<(string Key, double Prio, int Ord)>();
                        int ord = 0;
                        foreach (var prop in ms.Properties())
                        {
                            ord++;
                            if (!IsSafeFolderKey(prop.Name)) continue;
                            if (prop.Value is not JObject mo) continue;
                            // Issue/bug is: portrait priority used a different key and rediscovered disabled mods.
                            // Solution is: use the modlist priority including explicit zero and exclude disabled entries.
                            if (!(mo["bEnabled"]?.Value<bool>() ?? false)) { disabled.Add(prop.Name); continue; }
                            double prio = mo["defaultLoadOrder"]?.Value<double>() ?? 0.0;
                            if (mo["defaultLoadOrder"] == null)
                            {
                                foreach (var dir in new[] {normMods,extraModsDir}.Where(d=>!string.IsNullOrWhiteSpace(d)))
                                {
                                    string info = Path.Combine(dir,prop.Name,"mod.json");
                                    if (!File.Exists(info)) continue;
                                    try { prio = JObject.Parse(File.ReadAllText(info))["defaultLoadOrder"]?.Value<double>() ?? 0; }
                                    catch (JsonException) { prio=0; }
                                    break;
                                }
                            }
                            ranked.Add((prop.Name, prio, ord));
                        }
                        foreach (var item in ranked.OrderByDescending(x => x.Prio).ThenByDescending(x => x.Key,StringComparer.OrdinalIgnoreCase))
                        {
                            string cand1 = Path.Combine(normMods, item.Key);
                            if (Directory.Exists(cand1)) AddDir(cand1);
                            if (!string.IsNullOrWhiteSpace(extraModsDir))
                            {
                                string cand2 = Path.Combine(extraModsDir.Trim().Trim('"'), item.Key);
                                if (Directory.Exists(cand2)) AddDir(cand2);
                            }
                        }
                    }
                }
                catch { }
            }

            // 2. Any remaining mod subdirectories in Mods / extraModsDir (covers portrait packs installed on disk without explicit modlist.json ordering)
            try
            {
                foreach (string sub in Directory.EnumerateDirectories(normMods)) AddDir(sub);
            }
            catch { }
        }
        if (!string.IsNullOrWhiteSpace(extraModsDir) && Directory.Exists(extraModsDir))
        {
            try
            {
                foreach (string sub in Directory.EnumerateDirectories(extraModsDir.Trim().Trim('"'))) AddDir(sub);
            }
            catch { }
        }

        // 3. Base Game Content\Paks
        if (!string.IsNullOrWhiteSpace(normGame))
        {
            AddDir(Path.Combine(normGame, "MW5Mercs", "Content", "Paks"));
            AddDir(Path.Combine(normGame, "Content", "Paks"));
        }

        return dirs;
    }

    private static List<string> BuildCandidateTexturePaths(string id, string texturePath, string assetPath)
    {
        // Issue/bug is: List<string>.Contains(value, StringComparer) triggered CS1501 under net11.0-windows, and modded /PluginName/... Unreal mount paths were not normalized to Content/ paths.
        // Solution is: deduplicate candidate paths with a case-insensitive HashSet<string> while preserving priority order and expanding /Game/ and /<Plugin>/ mount paths.
        var list = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void AddUnique(string? s)
        {
            if (!string.IsNullOrWhiteSpace(s) && seen.Add(s)) list.Add(s);
        }
        void AddNorm(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return;
            string p = s.Replace('\\', '/').Trim().TrimStart('/');
            int dot = p.IndexOf('.');
            if (dot > 0 && !p.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase)) p = p[..dot] + ".uasset";
            if (p.StartsWith("Game/", StringComparison.OrdinalIgnoreCase))
            {
                AddUnique("MW5Mercs/Content/" + p[5..]);
                AddUnique(p[5..]);
            }
            else if (p.Contains('/'))
            {
                int slash = p.IndexOf('/');
                string rootSeg = p[..slash];
                string rest = p[(slash + 1)..];
                if (!rootSeg.Equals("MW5Mercs", StringComparison.OrdinalIgnoreCase) && !rootSeg.Equals("Plugins", StringComparison.OrdinalIgnoreCase))
                {
                    AddUnique($"{rootSeg}/Content/{rest}");
                    AddUnique($"MW5Mercs/Plugins/{rootSeg}/Content/{rest}");
                }
            }
            AddUnique(p);
            AddUnique(Path.GetFileNameWithoutExtension(p));
        }
        AddNorm(texturePath);
        if (!string.IsNullOrWhiteSpace(id))
        {
            AddUnique(id);
            AddUnique("T_" + id);
            AddUnique("Portrait_" + id);
            AddUnique(id + "_Texture");
        }
        if (!string.IsNullOrWhiteSpace(assetPath)) AddNorm(assetPath);
        return list;
    }

    private static string? FindMatchingKey(IEnumerable<string> keys, List<string> targetPaths)
    {
        foreach (string cand in targetPaths)
        {
            string candNoExt = cand.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) ? cand[..^7] : cand;
            foreach (string k in keys)
            {
                if (k.Equals(cand, StringComparison.OrdinalIgnoreCase)
                    || k.EndsWith("/" + cand, StringComparison.OrdinalIgnoreCase)
                    || k.EndsWith("/" + candNoExt + ".uasset", StringComparison.OrdinalIgnoreCase)
                    || Path.GetFileNameWithoutExtension(k).Equals(candNoExt, StringComparison.OrdinalIgnoreCase))
                {
                    return k;
                }
            }
        }
        return null;
    }

    private static byte[]? TryDecodeDirectFromDirectory(string directory, List<string> targetPaths)
    {
        try
        {
            if (!Directory.EnumerateFiles(directory, "*.pak", SearchOption.AllDirectories).Any()) return null;
            using var provider = new DefaultFileProvider(directory, SearchOption.AllDirectories, new VersionContainer(EGame.GAME_UE4_26), StringComparer.Ordinal);
            provider.Initialize();
            provider.SubmitKey(new FGuid(), new FAesKey(new byte[32]));
            string? matchedKey = FindMatchingKey(provider.Files.Keys.Where(k => k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase)), targetPaths);
            if (matchedKey == null) return null;
            return LoadAndDecodePackage(provider, matchedKey, directory, allowCrossDirLookup: true);
        }
        catch { return null; }
    }

    private static byte[]? TryDecodeKeyFromDirectory(string directory, string matchedKey, List<string> targetPaths)
    {
        try
        {
            using var provider = new DefaultFileProvider(directory, SearchOption.AllDirectories, new VersionContainer(EGame.GAME_UE4_26), StringComparer.Ordinal);
            provider.Initialize();
            provider.SubmitKey(new FGuid(), new FAesKey(new byte[32]));
            return LoadAndDecodePackage(provider, matchedKey, directory, allowCrossDirLookup: true);
        }
        catch { return null; }
    }

    private static byte[]? LoadAndDecodePackage(DefaultFileProvider provider, string matchedKey, string currentDir, bool allowCrossDirLookup)
    {
        var pkg = provider.LoadPackage(matchedKey);
        var linkedTexPaths = new List<string>();
        foreach (var export in pkg.GetExports())
        {
            if (string.Equals(export.ExportType, "Texture2D", StringComparison.OrdinalIgnoreCase))
            {
                byte[]? directPng = EncodeTexture2DExportToPng(export);
                if (directPng != null && directPng.Length > 0) return directPng;
            }
            if ((export.ExportType ?? "").Contains("PortraitAsset", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var root = JObject.Parse(JsonConvert.SerializeObject(export));
                    var props = root["Properties"] as JObject;
                    if (props != null)
                    {
                        foreach (var tok in props.DescendantsAndSelf().OfType<JProperty>())
                        {
                            if ((tok.Name.Equals("ObjectPath", StringComparison.OrdinalIgnoreCase) || tok.Name.Equals("AssetPathName", StringComparison.OrdinalIgnoreCase))
                                && tok.Value.Type == JTokenType.String)
                            {
                                string raw = (tok.Value.Value<string>() ?? "").Trim();
                                if (raw.StartsWith("/", StringComparison.Ordinal) && raw.Length > 2 && !raw.StartsWith("/Script/", StringComparison.OrdinalIgnoreCase))
                                {
                                    int dot = raw.IndexOf('.');
                                    string clean = (dot > 0 ? raw[..dot] : raw) + ".uasset";
                                    if (!linkedTexPaths.Any(x => x.Equals(clean, StringComparison.OrdinalIgnoreCase)))
                                        linkedTexPaths.Add(clean);
                                }
                            }
                        }
                    }
                }
                catch { }
            }
        }

        // If matchedKey was an MWPortraitAsset, resolve its linked Texture2D across priority-ordered directories first (so portrait replacers win), then in the same provider
        foreach (string linkedTexPath in linkedTexPaths)
        {
            var linkedTargets = BuildCandidateTexturePaths("", linkedTexPath, "");

            if (allowCrossDirLookup)
            {
                foreach (var entry in _dirIndex)
                {
                    if (entry.Dir.Equals(currentDir, StringComparison.OrdinalIgnoreCase)) continue;
                    string? crossKey = FindMatchingKey(entry.PortraitKeys, linkedTargets);
                    if (crossKey == null) continue;
                    try
                    {
                        using var crossProv = new DefaultFileProvider(entry.Dir, SearchOption.AllDirectories, new VersionContainer(EGame.GAME_UE4_26), StringComparer.Ordinal);
                        crossProv.Initialize();
                        crossProv.SubmitKey(new FGuid(), new FAesKey(new byte[32]));
                        byte[]? crossPng = LoadAndDecodePackage(crossProv, crossKey, entry.Dir, allowCrossDirLookup: false);
                        if (crossPng != null && crossPng.Length > 0) return crossPng;
                    }
                    catch { }
                }
            }

            string? texKey = FindMatchingKey(provider.Files.Keys.Where(k => k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase)), linkedTargets);
            if (texKey != null && !texKey.Equals(matchedKey, StringComparison.OrdinalIgnoreCase))
            {
                var texPkg = provider.LoadPackage(texKey);
                foreach (var exp in texPkg.GetExports())
                {
                    if (string.Equals(exp.ExportType, "Texture2D", StringComparison.OrdinalIgnoreCase))
                    {
                        byte[]? localPng = EncodeTexture2DExportToPng(exp);
                        if (localPng != null && localPng.Length > 0) return localPng;
                    }
                }
            }
        }
        return null;
    }

    private static byte[]? EncodeTexture2DExportToPng(object export)
    {
        var pd = GetMemberValue(export, "PlatformData");
        if (pd == null) return null;

        string fmt = (GetMemberValue(export, "Format")?.ToString() ?? "").ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(fmt) || fmt.Contains("UNKNOWN"))
            fmt = (GetMemberValue(pd, "PixelFormat")?.ToString() ?? "").ToUpperInvariant();

        if (GetMemberValue(pd, "Mips") is not System.Collections.IEnumerable mipsEnum) return null;

        object? bestMip = null;
        int bestW = 0, bestH = 0;
        byte[]? bestData = null;
        foreach (var mip in mipsEnum)
        {
            if (mip == null) continue;
            int w = Convert.ToInt32(GetMemberValue(mip, "SizeX") ?? 0);
            int h = Convert.ToInt32(GetMemberValue(mip, "SizeY") ?? 0);
            var bd = GetMemberValue(mip, "BulkData");
            var data = GetMemberValue(bd, "Data") as byte[];
            if (data == null || data.Length == 0 || w <= 0 || h <= 0 || w > 4096 || h > 4096) continue;
            if (bestMip == null || (w >= 128 && w <= 512 && (bestW < 128 || bestW > 512 || w < bestW)) || (bestW < 128 && w > bestW))
            {
                bestMip = mip; bestW = w; bestH = h; bestData = data;
            }
        }
        if (bestData == null || bestW <= 0 || bestH <= 0) return null;

        byte[]? bgra = null;
        if (fmt.Contains("B8G8R8A8")) bgra = DecodeBgra8(bestData, bestW, bestH);
        else if (fmt.Contains("R8G8B8A8")) bgra = DecodeRgba8ToBgra(bestData, bestW, bestH);
        else if (fmt.Contains("DXT1") || fmt.Contains("BC1")) bgra = DecodeDxt1(bestData, bestW, bestH);
        else if (fmt.Contains("DXT3") || fmt.Contains("BC2")) bgra = DecodeDxt3(bestData, bestW, bestH);
        else if (fmt.Contains("DXT5") || fmt.Contains("BC3")) bgra = DecodeDxt5(bestData, bestW, bestH);
        else if (fmt.Contains("PF_G8") || fmt == "G8") bgra = DecodeG8(bestData, bestW, bestH);
        if (bgra == null) return null;

        using var bmp = new System.Drawing.Bitmap(bestW, bestH, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var rect = new System.Drawing.Rectangle(0, 0, bestW, bestH);
        var bmpData = bmp.LockBits(rect, System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try
        {
            int stride = bmpData.Stride;
            int rowBytes = bestW * 4;
            for (int y = 0; y < bestH; y++)
            {
                System.Runtime.InteropServices.Marshal.Copy(bgra, y * rowBytes, IntPtr.Add(bmpData.Scan0, y * stride), rowBytes);
            }
        }
        finally
        {
            bmp.UnlockBits(bmpData);
        }

        int outW = bestW, outH = bestH;
        const int maxDim = 160;
        if (outW > maxDim || outH > maxDim)
        {
            double scale = Math.Min((double)maxDim / outW, (double)maxDim / outH);
            outW = Math.Max(1, (int)Math.Round(outW * scale));
            outH = Math.Max(1, (int)Math.Round(outH * scale));
            using var scaled = new System.Drawing.Bitmap(outW, outH, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = System.Drawing.Graphics.FromImage(scaled))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(bmp, 0, 0, outW, outH);
            }
            using var msScaled = new MemoryStream();
            scaled.Save(msScaled, System.Drawing.Imaging.ImageFormat.Png);
            return msScaled.ToArray();
        }

        using var ms = new MemoryStream();
        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        return ms.ToArray();
    }

    private static byte[]? DecodeG8(byte[] src, int w, int h)
    {
        int need = w * h;
        if (src.Length < need) return null;
        byte[] dst = new byte[need * 4];
        for (int i = 0; i < need; i++)
        {
            byte v = src[i];
            int di = i * 4;
            dst[di + 0] = v; dst[di + 1] = v; dst[di + 2] = v; dst[di + 3] = 255;
        }
        return dst;
    }

    private static byte[]? DecodeBgra8(byte[] src, int w, int h)
    {
        int need = w * h * 4;
        if (src.Length < need) return null;
        byte[] dst = new byte[need];
        Buffer.BlockCopy(src, 0, dst, 0, need);
        return dst;
    }

    private static byte[]? DecodeRgba8ToBgra(byte[] src, int w, int h)
    {
        int need = w * h * 4;
        if (src.Length < need) return null;
        byte[] dst = new byte[need];
        for (int i = 0; i < need; i += 4)
        {
            dst[i + 0] = src[i + 2];
            dst[i + 1] = src[i + 1];
            dst[i + 2] = src[i + 0];
            dst[i + 3] = src[i + 3];
        }
        return dst;
    }

    private static void Unpack565(ushort c, out byte r, out byte g, out byte b)
    {
        int r5 = (c >> 11) & 31;
        int g6 = (c >> 5) & 63;
        int b5 = c & 31;
        r = (byte)((r5 << 3) | (r5 >> 2));
        g = (byte)((g6 << 2) | (g6 >> 4));
        b = (byte)((b5 << 3) | (b5 >> 2));
    }

    private static byte[]? DecodeDxt1(byte[] src, int w, int h)
    {
        int bw = (w + 3) / 4, bh = (h + 3) / 4;
        if (src.Length < bw * bh * 8) return null;
        byte[] dst = new byte[w * h * 4];
        byte[] r = new byte[4], g = new byte[4], b = new byte[4], a = new byte[4];
        int off = 0;
        for (int by = 0; by < bh; by++)
        {
            for (int bx = 0; bx < bw; bx++)
            {
                ushort c0 = BitConverter.ToUInt16(src, off);
                ushort c1 = BitConverter.ToUInt16(src, off + 2);
                uint bits = BitConverter.ToUInt32(src, off + 4);
                off += 8;
                Unpack565(c0, out r[0], out g[0], out b[0]); a[0] = 255;
                Unpack565(c1, out r[1], out g[1], out b[1]); a[1] = 255;
                if (c0 > c1)
                {
                    r[2] = (byte)((2 * r[0] + r[1]) / 3); g[2] = (byte)((2 * g[0] + g[1]) / 3); b[2] = (byte)((2 * b[0] + b[1]) / 3); a[2] = 255;
                    r[3] = (byte)((r[0] + 2 * r[1]) / 3); g[3] = (byte)((g[0] + 2 * g[1]) / 3); b[3] = (byte)((b[0] + 2 * b[1]) / 3); a[3] = 255;
                }
                else
                {
                    r[2] = (byte)((r[0] + r[1]) / 2); g[2] = (byte)((g[0] + g[1]) / 2); b[2] = (byte)((b[0] + b[1]) / 2); a[2] = 255;
                    r[3] = 0; g[3] = 0; b[3] = 0; a[3] = 0;
                }
                for (int py = 0; py < 4; py++)
                {
                    int y = by * 4 + py;
                    for (int px = 0; px < 4; px++)
                    {
                        int x = bx * 4 + px;
                        int code = (int)((bits >> (2 * (py * 4 + px))) & 3);
                        if (x < w && y < h)
                        {
                            int di = (y * w + x) * 4;
                            dst[di + 0] = b[code]; dst[di + 1] = g[code]; dst[di + 2] = r[code]; dst[di + 3] = a[code];
                        }
                    }
                }
            }
        }
        return dst;
    }

    private static byte[]? DecodeDxt3(byte[] src, int w, int h)
    {
        int bw = (w + 3) / 4, bh = (h + 3) / 4;
        if (src.Length < bw * bh * 16) return null;
        byte[] dst = new byte[w * h * 4];
        byte[] r = new byte[4], g = new byte[4], b = new byte[4];
        int off = 0;
        for (int by = 0; by < bh; by++)
        {
            for (int bx = 0; bx < bw; bx++)
            {
                ulong aBits = BitConverter.ToUInt64(src, off);
                ushort c0 = BitConverter.ToUInt16(src, off + 8);
                ushort c1 = BitConverter.ToUInt16(src, off + 10);
                uint bits = BitConverter.ToUInt32(src, off + 12);
                off += 16;
                Unpack565(c0, out r[0], out g[0], out b[0]);
                Unpack565(c1, out r[1], out g[1], out b[1]);
                r[2] = (byte)((2 * r[0] + r[1]) / 3); g[2] = (byte)((2 * g[0] + g[1]) / 3); b[2] = (byte)((2 * b[0] + b[1]) / 3);
                r[3] = (byte)((r[0] + 2 * r[1]) / 3); g[3] = (byte)((g[0] + 2 * g[1]) / 3); b[3] = (byte)((b[0] + 2 * b[1]) / 3);
                for (int py = 0; py < 4; py++)
                {
                    int y = by * 4 + py;
                    for (int px = 0; px < 4; px++)
                    {
                        int x = bx * 4 + px;
                        int idx = py * 4 + px;
                        int code = (int)((bits >> (2 * idx)) & 3);
                        int a4 = (int)((aBits >> (4 * idx)) & 15);
                        if (x < w && y < h)
                        {
                            int di = (y * w + x) * 4;
                            dst[di + 0] = b[code]; dst[di + 1] = g[code]; dst[di + 2] = r[code]; dst[di + 3] = (byte)((a4 << 4) | a4);
                        }
                    }
                }
            }
        }
        return dst;
    }

    private static byte[]? DecodeDxt5(byte[] src, int w, int h)
    {
        int bw = (w + 3) / 4, bh = (h + 3) / 4;
        if (src.Length < bw * bh * 16) return null;
        byte[] dst = new byte[w * h * 4];
        byte[] r = new byte[4], g = new byte[4], b = new byte[4], al = new byte[8];
        int off = 0;
        for (int by = 0; by < bh; by++)
        {
            for (int bx = 0; bx < bw; bx++)
            {
                al[0] = src[off]; al[1] = src[off + 1];
                ulong aBits = 0;
                for (int k = 0; k < 6; k++) aBits |= ((ulong)src[off + 2 + k]) << (8 * k);
                if (al[0] > al[1])
                {
                    for (int k = 1; k <= 6; k++) al[k + 1] = (byte)(((7 - k) * al[0] + k * al[1]) / 7);
                }
                else
                {
                    for (int k = 1; k <= 4; k++) al[k + 1] = (byte)(((5 - k) * al[0] + k * al[1]) / 5);
                    al[6] = 0; al[7] = 255;
                }
                ushort c0 = BitConverter.ToUInt16(src, off + 8);
                ushort c1 = BitConverter.ToUInt16(src, off + 10);
                uint bits = BitConverter.ToUInt32(src, off + 12);
                off += 16;
                Unpack565(c0, out r[0], out g[0], out b[0]);
                Unpack565(c1, out r[1], out g[1], out b[1]);
                r[2] = (byte)((2 * r[0] + r[1]) / 3); g[2] = (byte)((2 * g[0] + g[1]) / 3); b[2] = (byte)((2 * b[0] + b[1]) / 3);
                r[3] = (byte)((r[0] + 2 * r[1]) / 3); g[3] = (byte)((g[0] + 2 * g[1]) / 3); b[3] = (byte)((b[0] + 2 * b[1]) / 3);
                for (int py = 0; py < 4; py++)
                {
                    int y = by * 4 + py;
                    for (int px = 0; px < 4; px++)
                    {
                        int x = bx * 4 + px;
                        int idx = py * 4 + px;
                        int code = (int)((bits >> (2 * idx)) & 3);
                        int acode = (int)((aBits >> (3 * idx)) & 7);
                        if (x < w && y < h)
                        {
                            int di = (y * w + x) * 4;
                            dst[di + 0] = b[code]; dst[di + 1] = g[code]; dst[di + 2] = r[code]; dst[di + 3] = al[acode];
                        }
                    }
                }
            }
        }
        return dst;
    }
}


internal static class PilotMetadataService
{
    // Issue/bug is: PilotMetadataService missed UE4 Blueprint UserDefinedStruct GUID suffixes on property names, missed DataTable row-key PilotQuirk tags and short Tier_Polarity_Subject row names, skipped non-trait PilotOverhaul tables/blueprints, and did not extract signed stat clauses from quirk tooltip text when numeric fields lived only in Blueprint graphs.
    // Solution is: strip Blueprint _<index>_<32hex> GUID suffixes before property and stat-key matching, scan PilotOverhaul tables/assets/blueprints (excluding media), match full or canonicalized PilotQuirk tags across both row keys and bodies, follow linked GameplayEffect modifiers, extract signed stat clauses from descriptions when structured fields are absent, and merge richer metadata across paks.
    private static readonly object CacheLock = new();
    private static string _cachedRootKey = "";
    private static object? _cachedPayload = null;
    private static readonly System.Text.RegularExpressions.Regex BlueprintGuidSuffixRx =
        new(@"_[0-9]+_[0-9A-Fa-f]{32}$", System.Text.RegularExpressions.RegexOptions.Compiled);
    private static readonly System.Text.RegularExpressions.Regex QuirkTagRx =
        new(@"PilotQuirk\.Quirks\.[A-Za-z0-9_.-]+", System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    private static readonly System.Text.RegularExpressions.Regex ShortQuirkRowRx =
        new(@"^(?:Stats[._])?(Tier[1-5])[._](Positive|Negative)[._]([A-Za-z0-9_]+)$", System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    private static readonly System.Text.RegularExpressions.Regex SignedTextStatRx =
        new(@"(?<![A-Za-z0-9])[+-]\d+(?:\.\d+)?%?(?:\s+[A-Za-z][A-Za-z0-9/\-]*){1,4}", System.Text.RegularExpressions.RegexOptions.Compiled);

    private sealed class TraitMeta
    {
        public string Id { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string Description { get; set; } = "";
        public List<string> Stats { get; set; } = new();
        public string SourceMod { get; set; } = "";
    }

    private sealed class QuirkMeta
    {
        public string Tag { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string Description { get; set; } = "";
        public List<string> Stats { get; set; } = new();
        public string SourceMod { get; set; } = "";
    }

    private static string StripBlueprintGuidSuffix(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return "";
        return BlueprintGuidSuffixRx.Replace(key.Trim(), "");
    }

    private static JToken? FindProp(JObject? obj, params string[] names)
    {
        if (obj == null) return null;
        foreach (string n in names)
        {
            if (obj[n] != null) return obj[n];
        }
        foreach (var p in obj.Properties())
        {
            string clean = StripBlueprintGuidSuffix(p.Name);
            foreach (string n in names)
            {
                if (clean.Equals(n, StringComparison.OrdinalIgnoreCase))
                    return p.Value;
            }
        }
        return null;
    }

    private static string ExtractCleanText(JToken? tok)
    {
        if (tok == null) return "";
        if (tok.Type == JTokenType.String) return (tok.Value<string>() ?? "").Trim();
        if (tok is JObject o)
        {
            foreach (string k in new[] { "LocalizedString", "SourceString", "CultureInvariantString", "Text", "DisplayName", "Name", "History" })
            {
                var found = FindProp(o, k);
                if (found != null)
                {
                    string v = ExtractCleanText(found);
                    if (!string.IsNullOrWhiteSpace(v)) return v;
                }
            }
        }
        return "";
    }

    private static string HumanizeStatName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        string s = StripBlueprintGuidSuffix(raw.Trim());
        int dot = s.LastIndexOf('.');
        if (dot >= 0 && dot + 1 < s.Length) s = s[(dot + 1)..];
        int colon = s.LastIndexOf(':');
        if (colon >= 0 && colon + 1 < s.Length) s = s[(colon + 1)..];
        s = System.Text.RegularExpressions.Regex.Replace(s, "([a-z0-9])([A-Z])", "$1 $2");
        s = s.Replace('_', ' ').Trim();
        return s;
    }

    private static double? ExtractNumericValue(JToken? tok)
    {
        if (tok == null) return null;
        if (tok.Type == JTokenType.Float || tok.Type == JTokenType.Integer) return tok.Value<double>();
        if (tok is JObject o)
        {
            foreach (string k in new[] { "Value", "ScalableFloatMagnitude", "Magnitude", "FloatValue", "BaseValue", "Amount", "Delta", "Scalar", "ModifierValue", "ModValue", "StatValue", "CapBonus", "SkillBonus", "TierBonus", "Bonus" })
            {
                var found = FindProp(o, k);
                if (found != null)
                {
                    double? nested = ExtractNumericValue(found);
                    if (nested.HasValue) return nested;
                }
            }
        }
        return null;
    }

    private static string FormatSignedStat(string label, double val, string opHint = "")
    {
        string cleanLabel = HumanizeStatName(label);
        if (string.IsNullOrWhiteSpace(cleanLabel)) return "";
        string kl = cleanLabel.ToLowerInvariant();
        string op = (opHint ?? "").ToLowerInvariant();

        bool isMult = op.Contains("mult") || op.Contains("scale") || kl.Contains("mult") || kl.Contains("scale");
        if (isMult)
        {
            if (Math.Abs(val - 1.0) < 1e-6) return "";
            double pct = Math.Round((val - 1.0) * 100.0, 1);
            if (Math.Abs(pct) < 1e-6) return "";
            return $"{cleanLabel}: {(pct > 0 ? "+" : "")}{pct}%";
        }
        if ((kl.Contains("percent") || kl.Contains("pct") || kl.Contains("chance") || kl.Contains("rate") || kl.Contains("ratio"))
            && Math.Abs(val) > 0 && Math.Abs(val) <= 2.0)
        {
            double pct = Math.Round(val * 100.0, 1);
            if (Math.Abs(pct) < 1e-6) return "";
            return $"{cleanLabel}: {(pct > 0 ? "+" : "")}{pct}%";
        }
        double rounded = Math.Round(val, 2);
        if (Math.Abs(rounded) < 1e-6) return "";
        return $"{cleanLabel}: {(rounded > 0 ? "+" : "")}{rounded}";
    }

    private static bool IsStatKeyName(string key)
    {
        string kl = StripBlueprintGuidSuffix(key).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(kl)) return false;
        if (kl == "id" || kl == "index" || kl == "tier" || kl == "priority" || kl == "version" || kl == "flags"
            || kl == "order" || kl == "uid" || kl == "guid" || kl == "rarity" || kl == "weight" || kl == "sortorder")
            return false;
        string[] tokens =
        {
            "bonus", "mult", "mod", "damage", "heat", "cool", "range", "speed", "armor", "evas", "shield",
            "skill", "ballist", "energy", "missile", "salvage", "cost", "upkeep", "chance", "rate", "xp",
            "exp", "cap", "health", "injur", "crit", "spread", "recoil", "velocity", "proj", "dissipat",
            "sensor", "radar", "lock", "turn", "accel", "torso", "melee", "salary", "pay", "reput",
            "wage", "fatigue", "affinity", "potential", "rank", "accuracy", "duration", "gunnery",
            "piloting", "tactics", "ecm", "bap", "jam", "jump", "ammo", "structure", "internal",
            "repair", "recovery", "morale", "loyalty", "max", "min"
        };
        foreach (string t in tokens)
        {
            if (kl.Contains(t, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    private static List<string> ExtractSignedStatsFromText(string text)
    {
        var results = new List<string>();
        if (string.IsNullOrWhiteSpace(text)) return results;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Text.RegularExpressions.Match m in SignedTextStatRx.Matches(text))
        {
            string val = m.Value.Trim().TrimEnd('.', ',', ';', ':', ')');
            if (val.Length >= 4 && seen.Add(val))
                results.Add(val);
            if (results.Count >= 6) break;
        }
        return results;
    }

    private static List<string> ExtractStatSummaries(JObject props, string fallbackDescription = "")
    {
        var stats = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddStat(string formatted)
        {
            if (!string.IsNullOrWhiteSpace(formatted) && seen.Add(formatted)) stats.Add(formatted);
        }

        void Walk(JToken? tok, int depth)
        {
            if (tok == null || depth > 7) return;
            if (tok is JObject obj)
            {
                // 1. Check paired struct pattern: Attribute/Stat/Skill/Tag + Value/Magnitude/Amount/ModifierMagnitude (+ optional ModifierOp)
                string pairedLabel = "";
                var labelTok = FindProp(obj, "AttributeName", "Attribute", "Stat", "StatName", "StatType", "TargetStat", "PropertyName", "ModifierType", "Skill", "SkillType", "Key", "GameplayTag", "TagName");
                if (labelTok != null)
                {
                    string cand = "";
                    if (labelTok is JObject subObj)
                        cand = ExtractCleanText(FindProp(subObj, "AttributeName", "TagName", "Name", "ObjectName"));
                    else
                        cand = ExtractCleanText(labelTok);
                    if (!string.IsNullOrWhiteSpace(cand) && !cand.StartsWith("PilotQuirk.", StringComparison.OrdinalIgnoreCase))
                        pairedLabel = cand;
                }
                if (!string.IsNullOrWhiteSpace(pairedLabel))
                {
                    string opHint = ExtractCleanText(FindProp(obj, "ModifierOp", "Operation", "Op"));
                    var valTok = FindProp(obj, "ModifierMagnitude", "Magnitude", "ScalableFloatMagnitude", "Value", "Amount", "Delta", "FloatValue", "BaseValue", "Scalar", "Bonus", "ModifierValue", "ModValue", "StatValue", "CapBonus", "SkillBonus", "TierBonus");
                    double? pairedVal = ExtractNumericValue(valTok);
                    if (pairedVal.HasValue)
                    {
                        AddStat(FormatSignedStat(pairedLabel, pairedVal.Value, opHint));
                    }
                }

                // 2. Check direct stat-named numeric or ScalableFloat properties (Blueprint GUID suffix aware)
                foreach (var p in obj.Properties())
                {
                    string k = StripBlueprintGuidSuffix(p.Name);
                    if (p.Value.Type == JTokenType.Float || p.Value.Type == JTokenType.Integer)
                    {
                        if (IsStatKeyName(k))
                            AddStat(FormatSignedStat(k, p.Value.Value<double>()));
                    }
                    else if (p.Value is JObject childObj)
                    {
                        if (IsStatKeyName(k))
                        {
                            var nestedVal = ExtractNumericValue(childObj);
                            if (nestedVal.HasValue)
                                AddStat(FormatSignedStat(k, nestedVal.Value));
                        }
                        Walk(childObj, depth + 1);
                    }
                    else if (p.Value is JArray arr)
                    {
                        Walk(arr, depth + 1);
                    }
                }
            }
            else if (tok is JArray arr)
            {
                foreach (var item in arr) Walk(item, depth + 1);
            }
        }

        Walk(props, 0);
        if (stats.Count == 0 && !string.IsNullOrWhiteSpace(fallbackDescription))
        {
            foreach (string s in ExtractSignedStatsFromText(fallbackDescription))
                AddStat(s);
        }
        return stats.Take(10).ToList();
    }

    private static List<string> ExtractLinkedEffectPaths(JObject props)
    {
        var paths = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Walk(JToken? tok, int depth)
        {
            if (tok == null || depth > 6) return;
            if (tok is JObject obj)
            {
                foreach (var p in obj.Properties())
                {
                    string cleanName = StripBlueprintGuidSuffix(p.Name);
                    if ((cleanName.Equals("ObjectPath", StringComparison.OrdinalIgnoreCase) || cleanName.Equals("AssetPathName", StringComparison.OrdinalIgnoreCase))
                        && p.Value.Type == JTokenType.String)
                    {
                        string raw = (p.Value.Value<string>() ?? "").Trim();
                        if (raw.StartsWith("/", StringComparison.Ordinal) && raw.Length > 2
                            && !raw.StartsWith("/Script/", StringComparison.OrdinalIgnoreCase)
                            && (raw.Contains("GE_", StringComparison.OrdinalIgnoreCase)
                             || raw.Contains("Effect", StringComparison.OrdinalIgnoreCase)
                             || raw.Contains("Quirk", StringComparison.OrdinalIgnoreCase)
                             || raw.Contains("Trait", StringComparison.OrdinalIgnoreCase)
                             || raw.Contains("Buff", StringComparison.OrdinalIgnoreCase)
                             || raw.Contains("Stat", StringComparison.OrdinalIgnoreCase)
                             || raw.Contains("Skill", StringComparison.OrdinalIgnoreCase)))
                        {
                            int dot = raw.IndexOf('.');
                            string clean = (dot > 0 ? raw[..dot] : raw) + ".uasset";
                            if (seen.Add(clean)) paths.Add(clean);
                        }
                    }
                    else if (p.Value is JObject || p.Value is JArray)
                    {
                        Walk(p.Value, depth + 1);
                    }
                }
            }
            else if (tok is JArray arr)
            {
                foreach (var item in arr) Walk(item, depth + 1);
            }
        }
        Walk(props, 0);
        return paths;
    }

    private static void EnrichStatsFromLinkedEffects(DefaultFileProvider provider, JObject sourceProps, List<string> targetStats)
    {
        var linkedPaths = ExtractLinkedEffectPaths(sourceProps);
        if (linkedPaths.Count == 0) return;
        var seen = new HashSet<string>(targetStats, StringComparer.OrdinalIgnoreCase);
        var uassetKeys = provider.Files.Keys.Where(k => k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase)).ToList();

        foreach (string lp in linkedPaths.Take(4))
        {
            string baseName = Path.GetFileNameWithoutExtension(lp);
            string? match = uassetKeys.FirstOrDefault(k =>
                k.EndsWith("/" + baseName + ".uasset", StringComparison.OrdinalIgnoreCase)
                || Path.GetFileNameWithoutExtension(k).Equals(baseName, StringComparison.OrdinalIgnoreCase));
            if (match == null) continue;
            try
            {
                var effPkg = provider.LoadPackage(match);
                foreach (var effExp in effPkg.GetExports())
                {
                    var effRoot = JObject.Parse(JsonConvert.SerializeObject(effExp));
                    var effProps = effRoot["Properties"] as JObject;
                    if (effProps == null) continue;
                    foreach (string s in ExtractStatSummaries(effProps))
                    {
                        if (seen.Add(s)) targetStats.Add(s);
                    }
                }
            }
            catch { }
        }
    }

    private static string ResolveQuirkTagFromRow(string rowKey, JObject rowProps, bool isQuirkTable)
    {
        var tagTok = FindProp(rowProps, "QuirkTag", "GameplayTag", "Tag", "TagName", "QuirkGameplayTag", "PilotQuirkTag");
        if (tagTok != null)
        {
            string explicitText = tagTok.ToString(Formatting.None);
            var mExplicit = QuirkTagRx.Match(explicitText);
            if (mExplicit.Success) return mExplicit.Value;
        }
        var mKey = QuirkTagRx.Match(rowKey);
        if (mKey.Success) return mKey.Value;
        string rowText = rowProps.ToString(Formatting.None);
        var mBody = QuirkTagRx.Match(rowText);
        if (mBody.Success) return mBody.Value;
        if (isQuirkTable)
        {
            var mShort = ShortQuirkRowRx.Match(rowKey.Trim());
            if (mShort.Success)
            {
                return $"PilotQuirk.Quirks.Stats.{mShort.Groups[1].Value}.{mShort.Groups[2].Value}.{mShort.Groups[3].Value}";
            }
        }
        return "";
    }

    private static bool IsExcludedMediaAsset(string key)
    {
        string kl = key.ToLowerInvariant();
        if (kl.Contains("/textures/") || kl.Contains("/audio/") || kl.Contains("/sound/") || kl.Contains("/voices/")
            || kl.Contains("/portraits/") || kl.Contains("/materials/") || kl.Contains("/meshes/") || kl.Contains("/animations/")
            || kl.Contains("/icons/") || kl.Contains("/movies/") || kl.Contains("/video/"))
            return true;
        string fn = Path.GetFileNameWithoutExtension(kl);
        return fn.StartsWith("t_", StringComparison.Ordinal) || fn.StartsWith("mi_", StringComparison.Ordinal)
            || fn.StartsWith("sm_", StringComparison.Ordinal) || fn.StartsWith("sk_", StringComparison.Ordinal);
    }

    private static void MergeTrait(Dictionary<string, TraitMeta> map, TraitMeta incoming)
    {
        if (string.IsNullOrWhiteSpace(incoming.Id)) return;
        if (!map.TryGetValue(incoming.Id, out var existing))
        {
            map[incoming.Id] = incoming;
            return;
        }
        if (!string.Equals(existing.SourceMod,incoming.SourceMod,StringComparison.OrdinalIgnoreCase)) return;
        if ((string.IsNullOrWhiteSpace(existing.DisplayName) || existing.DisplayName.Equals(existing.Id, StringComparison.OrdinalIgnoreCase))
            && !string.IsNullOrWhiteSpace(incoming.DisplayName))
            existing.DisplayName = incoming.DisplayName;
        if (string.IsNullOrWhiteSpace(existing.Description) && !string.IsNullOrWhiteSpace(incoming.Description))
            existing.Description = incoming.Description;
        if (incoming.Stats.Count > 0)
        {
            var seen = new HashSet<string>(existing.Stats, StringComparer.OrdinalIgnoreCase);
            foreach (string s in incoming.Stats) if (seen.Add(s)) existing.Stats.Add(s);
        }
    }

    private static void MergeQuirk(Dictionary<string, QuirkMeta> map, QuirkMeta incoming)
    {
        if (string.IsNullOrWhiteSpace(incoming.Tag)) return;
        if (!map.TryGetValue(incoming.Tag, out var existing))
        {
            map[incoming.Tag] = incoming;
            return;
        }
        if (!string.Equals(existing.SourceMod,incoming.SourceMod,StringComparison.OrdinalIgnoreCase)) return;
        if (string.IsNullOrWhiteSpace(existing.DisplayName) && !string.IsNullOrWhiteSpace(incoming.DisplayName))
            existing.DisplayName = incoming.DisplayName;
        if (string.IsNullOrWhiteSpace(existing.Description) && !string.IsNullOrWhiteSpace(incoming.Description))
            existing.Description = incoming.Description;
        if (incoming.Stats.Count > 0)
        {
            var seen = new HashSet<string>(existing.Stats, StringComparer.OrdinalIgnoreCase);
            foreach (string s in incoming.Stats) if (seen.Add(s)) existing.Stats.Add(s);
        }
    }

    public static object ListTraitsAndQuirks(string gameDir, string modsDir, string extraModsDir, bool forceRefresh = false)
    {
        lock (CacheLock)
        {
            var (effGame, effMods, effExtra) = PortraitThumbnailService.ResolveEffectiveRoots(gameDir, modsDir, extraModsDir);
            // Issue/bug is: reusing paths hid updated pilot packs and changed load order.
            // Solution is: include pack identities, write times and ordered directories in the cache key.
            var dirs = PortraitThumbnailService.BuildPrioritySearchDirs(effGame, effMods, effExtra);
            string stamp = string.Join("|",dirs.SelectMany(d=>Directory.EnumerateFiles(d,"*.pak",new EnumerationOptions { RecurseSubdirectories=true, IgnoreInaccessible=true }))
                .Select(f=>new FileInfo(f)).Select(f=>$"{f.FullName}:{f.Length}:{f.LastWriteTimeUtc.Ticks}"));
            string rootKey = $"{effGame}|{effMods}|{effExtra}|{stamp}";
            if (!forceRefresh && _cachedPayload != null && _cachedRootKey.Equals(rootKey, StringComparison.OrdinalIgnoreCase))
                return _cachedPayload;


            var traitsById = new Dictionary<string, TraitMeta>(StringComparer.OrdinalIgnoreCase);
            var quirksByTag = new Dictionary<string, QuirkMeta>(StringComparer.OrdinalIgnoreCase);

            int failedSources = 0, failedAssets = 0;
            foreach (string dir in dirs)
            {
                try
                {
                    if (!Directory.EnumerateFiles(dir, "*.pak", SearchOption.AllDirectories).Any()) continue;
                    string packName = PortraitThumbnailService.ResolvePackDisplayName(dir);
                    bool isPilotMod = packName.Contains("pilot", StringComparison.OrdinalIgnoreCase)
                        || Path.GetFileName(dir.TrimEnd('\\', '/')).Contains("pilot", StringComparison.OrdinalIgnoreCase);

                    using var provider = new DefaultFileProvider(dir, SearchOption.AllDirectories, new VersionContainer(EGame.GAME_UE4_26), StringComparer.Ordinal);
                    provider.Initialize();
                    provider.SubmitKey(new FGuid(), new FAesKey(new byte[32]));

                    var candidateKeys = provider.Files.Keys
                        .Where(k => k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase)
                                 && !IsExcludedMediaAsset(k)
                                 && (k.Contains("pilottrait", StringComparison.OrdinalIgnoreCase)
                                  || k.Contains("pilot_trait", StringComparison.OrdinalIgnoreCase)
                                  || k.Contains("/traits/", StringComparison.OrdinalIgnoreCase)
                                  || k.Contains("quirk", StringComparison.OrdinalIgnoreCase)
                                  || (isPilotMod && (k.Contains("dt_", StringComparison.OrdinalIgnoreCase)
                                                  || k.Contains("datatable", StringComparison.OrdinalIgnoreCase)
                                                  || k.Contains("table", StringComparison.OrdinalIgnoreCase)
                                                  || k.Contains("trait", StringComparison.OrdinalIgnoreCase)
                                                  || k.Contains("stat", StringComparison.OrdinalIgnoreCase)
                                                  || k.Contains("skill", StringComparison.OrdinalIgnoreCase)
                                                  || k.Contains("perk", StringComparison.OrdinalIgnoreCase)
                                                  || k.Contains("effect", StringComparison.OrdinalIgnoreCase)
                                                  || k.Contains("ge_", StringComparison.OrdinalIgnoreCase)
                                                  || k.Contains("buff", StringComparison.OrdinalIgnoreCase)))))
                        .ToList();

                    foreach (string key in candidateKeys)
                    {
                        try
                        {
                            bool isQuirkAsset = key.Contains("quirk", StringComparison.OrdinalIgnoreCase);
                            var pkg = provider.LoadPackage(key);
                            foreach (var export in pkg.GetExports())
                            {
                                string expType = export.ExportType ?? "";
                                if (expType.Contains("PilotTrait", StringComparison.OrdinalIgnoreCase))
                                {
                                    string itemId = Path.GetFileNameWithoutExtension(key);
                                    if (string.IsNullOrWhiteSpace(itemId)) continue;
                                    var root = JObject.Parse(JsonConvert.SerializeObject(export));
                                    var props = root["Properties"] as JObject ?? new JObject();
                                    string dn = ExtractCleanText(FindProp(props, "DisplayName", "TraitName", "Name", "Title"));
                                    string desc = ExtractCleanText(FindProp(props, "Description", "TraitDescription", "ShortDescription", "Tooltip"));
                                    var stats = ExtractStatSummaries(props, desc);
                                    EnrichStatsFromLinkedEffects(provider, props, stats);
                                    MergeTrait(traitsById, new TraitMeta
                                    {
                                        Id = itemId,
                                        DisplayName = string.IsNullOrWhiteSpace(dn) ? itemId : dn,
                                        Description = desc,
                                        Stats = stats,
                                        SourceMod = packName
                                    });
                                }
                                else if (expType.Equals("DataTable", StringComparison.OrdinalIgnoreCase)
                                      || expType.Contains("Quirk", StringComparison.OrdinalIgnoreCase)
                                      || expType.Contains("Trait", StringComparison.OrdinalIgnoreCase)
                                      || expType.Contains("DataAsset", StringComparison.OrdinalIgnoreCase)
                                      || isQuirkAsset)
                                {
                                    var root = JObject.Parse(JsonConvert.SerializeObject(export));
                                    var rowsObj = (root["Rows"] as JObject)
                                        ?? (root["RowMap"] as JObject)
                                        ?? ((root["Properties"] as JObject)?["RowMap"] as JObject);
                                    if (rowsObj != null)
                                    {
                                        bool quirkTable = isQuirkAsset || expType.Contains("Quirk", StringComparison.OrdinalIgnoreCase);
                                        foreach (var rProp in rowsObj.Properties())
                                        {
                                            if (rProp.Value is not JObject rawRow) continue;
                                            // Unwrap CUE4Parse FStructFallback Properties object
                                            var rowProps = (rawRow["Properties"] as JObject) ?? rawRow;
                                            string tag = ResolveQuirkTagFromRow(rProp.Name, rowProps, quirkTable);
                                            if (!string.IsNullOrWhiteSpace(tag))
                                            {
                                                string dn = ExtractCleanText(FindProp(rowProps, "DisplayName", "Name", "Title", "QuirkName", "Label"));
                                                string desc = ExtractCleanText(FindProp(rowProps, "Description", "Tooltip", "EffectDescription", "ShortDescription", "Details", "QuirkDescription", "Desc"));
                                                var stats = ExtractStatSummaries(rowProps, desc);
                                                EnrichStatsFromLinkedEffects(provider, rowProps, stats);
                                                MergeQuirk(quirksByTag, new QuirkMeta
                                                {
                                                    Tag = tag,
                                                    DisplayName = dn,
                                                    Description = desc,
                                                    Stats = stats,
                                                    SourceMod = packName
                                                });
                                            }
                                            else if (rProp.Name.Contains("PilotTrait", StringComparison.OrdinalIgnoreCase)
                                                  || key.Contains("trait", StringComparison.OrdinalIgnoreCase))
                                            {
                                                string tid = rProp.Name.Trim();
                                                if (string.IsNullOrWhiteSpace(tid) || tid.Length < 3) continue;
                                                string dn = ExtractCleanText(FindProp(rowProps, "DisplayName", "TraitName", "Name", "Title"));
                                                string desc = ExtractCleanText(FindProp(rowProps, "Description", "TraitDescription", "Tooltip", "ShortDescription"));
                                                var stats = ExtractStatSummaries(rowProps, desc);
                                                EnrichStatsFromLinkedEffects(provider, rowProps, stats);
                                                if (!string.IsNullOrWhiteSpace(dn) || !string.IsNullOrWhiteSpace(desc) || stats.Count > 0)
                                                {
                                                    MergeTrait(traitsById, new TraitMeta
                                                    {
                                                        Id = tid,
                                                        DisplayName = string.IsNullOrWhiteSpace(dn) ? tid : dn,
                                                        Description = desc,
                                                        Stats = stats,
                                                        SourceMod = packName
                                                    });
                                                }
                                            }
                                        }
                                    }
                                    else if (root["Properties"] is JObject qProps)
                                    {
                                        string tag = ResolveQuirkTagFromRow(Path.GetFileNameWithoutExtension(key), qProps, isQuirkAsset);
                                        if (!string.IsNullOrWhiteSpace(tag))
                                        {
                                            string dn = ExtractCleanText(FindProp(qProps, "DisplayName", "Name", "Title", "QuirkName", "Label"));
                                            string desc = ExtractCleanText(FindProp(qProps, "Description", "Tooltip", "EffectDescription", "ShortDescription", "Details", "QuirkDescription"));
                                            var stats = ExtractStatSummaries(qProps, desc);
                                            EnrichStatsFromLinkedEffects(provider, qProps, stats);
                                            MergeQuirk(quirksByTag, new QuirkMeta
                                            {
                                                Tag = tag,
                                                DisplayName = dn,
                                                Description = desc,
                                                Stats = stats,
                                                SourceMod = packName
                                            });
                                        }
                                    }
                                }
                            }
                        }
                        catch { failedAssets++; }
                    }
                }
                catch { failedSources++; }
            }

            _cachedPayload = new
            {
                failedSources, failedAssets,
                traits = traitsById.Values.Select(t => new { id = t.Id, displayName = t.DisplayName, description = t.Description, stats = t.Stats, sourceMod = t.SourceMod }).ToList(),
                quirks = quirksByTag.Values.Select(q => new { tag = q.Tag, displayName = q.DisplayName, description = q.Description, stats = q.Stats, sourceMod = q.SourceMod }).ToList()
            };
            _cachedRootKey = rootKey;
            return _cachedPayload;
        }
    }
}
