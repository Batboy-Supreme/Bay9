using System.Diagnostics;
using System.Reflection;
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
    public int PakCount { get; set; }
    public long TotalBytes { get; set; }
    public long LatestWriteTicks { get; set; }

    public bool Matches(SourceFingerprint? other) =>
        other != null && PakCount == other.PakCount && TotalBytes == other.TotalBytes && LatestWriteTicks == other.LatestWriteTicks;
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
    public int CompletedSources { get; set; }
    public int TotalSources { get; set; }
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
}

internal sealed class SaveCampaignProgressDto
{
    public string CurrentDateDisplay { get; set; } = "Unknown";
    public string StartDateDisplay { get; set; } = "Unknown";
    public int CurrentYear { get; set; } = 3015;
    public int DaysElapsed { get; set; }
    public string TrackedObjective { get; set; } = "";
    public List<string> ActiveObjectives { get; set; } = new();
    public List<string> HistoryEvents { get; set; } = new();
    public List<DlcPathwayDto> DlcPathways { get; set; } = new();
}

internal sealed class SaveLoadResponse
{
    public string SavePath { get; set; } = "";
    public string FileName { get; set; } = "";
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
    public string SavePath { get; set; } = "";
    public long Cbills { get; set; }
    public int? Reputation { get; set; }
    public List<SaveItemDto> Weapons { get; set; } = new();
    public List<SaveItemDto> Equipment { get; set; } = new();
    public List<SaveFactionStandingDto>? FactionStandings { get; set; }
    public List<SavePilotDto>? Pilots { get; set; }
    public List<string>? UnlockedMechTraits { get; set; }
}

internal sealed class AddMechRequest
{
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
    public string SavePath { get; set; } = "";
    public string GuidHex { get; set; } = "";
    public string TargetMode { get; set; } = "active"; // "active" or "cold"
}

internal sealed class DeleteMechRequest
{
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
        public int BlockStart { get; set; }
        public int BlockEnd { get; set; }
        public long Cbills { get; set; }
        public List<SaveItemDto> Weapons { get; set; } = new();
        public List<SaveItemDto> Equipment { get; set; } = new();
    }

    private static readonly object SessionBackupLock = new();
    private static readonly HashSet<string> SessionBackedUpSaves = new(StringComparer.OrdinalIgnoreCase);

    public static SaveLoadResponse LoadSave(string savePath)
    {
        if (string.IsNullOrWhiteSpace(savePath) || !File.Exists(savePath))
        {
            throw new FileNotFoundException("Save file not found.", savePath);
        }
        lock (SessionBackupLock) { SessionBackedUpSaves.Remove(Path.GetFullPath(savePath)); }

        byte[] data = File.ReadAllBytes(savePath);
        var layout = ParseLayout(data);
        var (hasRep, reputation, factions) = ParseMercCompany(data);
        var (mechs, bayCap) = ParseOwnedMechs(data);
        var pilots = ParsePilots(data);
        var (cantinasLocked, unlockedTraits) = ParseCantinaState(data);

        return new SaveLoadResponse
        {
            SavePath = savePath,
            FileName = Path.GetFileName(savePath),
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
            CampaignProgress = ParseCampaignProgress(data, cantinasLocked)
        };
    }

    public static (string BackupPath, int WeaponCount, int EquipmentCount, long Cbills, int FactionsUpdated) WriteSave(SaveWriteRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.SavePath) || !File.Exists(req.SavePath))
        {
            throw new FileNotFoundException("Save file not found.", req.SavePath);
        }

        byte[] orig = File.ReadAllBytes(req.SavePath);
        var layout = ParseLayout(orig);

        EnsureSaveWritable(req.SavePath);

        var weaponsClean = (req.Weapons ?? new List<SaveItemDto>())
            .Where(w => !string.IsNullOrWhiteSpace(w.ItemId) && w.Count > 0)
            .ToList();
        var equipClean = (req.Equipment ?? new List<SaveItemDto>())
            .Where(e => !string.IsNullOrWhiteSpace(e.ItemId) && e.Count > 0)
            .ToList();

        byte[] newBlock = BuildInventoryThreeProps(req.Cbills, weaponsClean, equipClean);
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
        if (req.UnlockedMechTraits != null)
        {
            var (isLocked, _) = ParseCantinaState(output);
            if (!isLocked)
            {
                output = PatchUnlockedTraits(output, req.UnlockedMechTraits);
            }
        }

        // Issue/bug is: mechs moved to Cold Storage in v1.0.0/v1.0.1 had slot=0 in MechStorageList without EMechLoadoutType::ColdStorageLoadout, causing MW5 to drop them back into the Active MechBay on load.
        // Solution is: automatically stamp EMechLoadoutType::ColdStorageLoadout onto any owned slot-0 mech missing the tag on save.
        output = RepairUntaggedColdStorageMechs(output);
        // Issue/bug is: already-outfitted Bay9-added mechs in YAML saves were missing YAML_VANILLA_COUNTERWEIGHT_SLOT / YAML_VANILLA_UAVCOMPONENT in CenterTorso and broke on mission spawn.
        // Solution is: repair any owned mech missing that hidden CenterTorso slot when saving a YAML save.
        output = RepairYamlCounterweightOnOwnedMechs(output);

        string backupPath = CreateBackupAndWriteAtomically(req.SavePath, output);

        return (backupPath, weaponsClean.Count, equipClean.Count, req.Cbills, factionsUpdated);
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

        int invEnd = invObjSizeOffset + 8 + 1 + (int)invObjSize;
        int cbillsPropStart = -1;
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

            if (propName == "AvailableCBills" && propType == "StructProperty")
            {
                cbillsPropStart = propStart;
                cbills = ParseCBills(data, valStart, valEnd);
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
            BlockStart = cbillsPropStart,
            BlockEnd = equipPropEnd,
            Cbills = cbills,
            Weapons = weapons,
            Equipment = equipment
        };
    }

    private static long ParseCBills(byte[] data, int start, int end)
    {
        int pos = start;
        while (pos < end)
        {
            string name = ReadFString(data, ref pos);
            if (string.IsNullOrEmpty(name) || name == "None") break;
            string ptype = ReadFString(data, ref pos);
            ulong psize = BitConverter.ToUInt64(data, pos);
            pos += 8 + 1;
            if (name == "Value" && ptype == "Int64Property" && psize == 8) return BitConverter.ToInt64(data, pos);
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
                    _ = ReadFString(data, ref p);
                    _ = ReadFString(data, ref p);
                    _ = BitConverter.ToUInt64(data, p); p += 8;
                    _ = ReadFString(data, ref p);
                    p += 16 + 1;
                    for (int i = 0; i < count && p < arrEnd; i++)
                    {
                        items.Add(ParseSingleInventoryElement(data, ref p, arrEnd));
                    }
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

    public static (string BackupPath, string Location, int BaySlot, int WeaponsLoaded, int EquipmentLoaded, bool UsedStockLoadout) AddStockMechToSave(string savePath, StockMechBlueprint bp, bool preferActiveBay)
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

        string backupPath = CreateBackupAndWriteAtomically(savePath, output);

        int equipTotal = bp.PartEquipment.Sum(pe => pe.SlottedEquipment.Count);
        string loc = assignedBay > 0 ? $"Active Bay #{assignedBay}" : (preferActiveBay ? "Cold Storage (All Active Bays Full)" : "Cold Storage");
        return (backupPath, loc, assignedBay, bp.Weapons.Count, equipTotal, bp.FoundLoadoutAsset);
    }

    public static (string BackupPath, string Location, int BaySlot) MoveMechBayInPlace(string savePath, string guidHex, bool moveToActive)
    {
        if (string.IsNullOrWhiteSpace(savePath) || !File.Exists(savePath))
            throw new FileNotFoundException("Save file not found.", savePath);
        if (string.IsNullOrWhiteSpace(guidHex) || guidHex.Length != 32)
            throw new InvalidDataException("Invalid Mech GUID.");

        byte[] targetGuid = Convert.FromHexString(guidHex);
        byte[] output = File.ReadAllBytes(savePath);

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

        string backupPath = CreateBackupAndWriteAtomically(savePath, output);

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

                byte[] slotElem = BuildYamlCounterweightSlotElement(seCount);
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

    public static (string BackupPath, string RemovedAssetId) DeleteMechFromSave(string savePath, string guidHex)
    {
        if (string.IsNullOrWhiteSpace(savePath) || !File.Exists(savePath))
            throw new FileNotFoundException("Save file not found.", savePath);
        if (string.IsNullOrWhiteSpace(guidHex) || guidHex.Length != 32)
            throw new InvalidDataException("Invalid Mech GUID.");

        byte[] targetGuid = Convert.FromHexString(guidHex);
        byte[] orig = File.ReadAllBytes(savePath);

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

        string backupPath = CreateBackupAndWriteAtomically(savePath, output);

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

    private static List<SavePilotDto> ParsePilots(byte[] data)
    {
        var pilots = new List<SavePilotDto>();
        int rmStart = IndexOfAscii(data, "/Script/MechWarrior.MWRosterModel\0", 0);
        if (rmStart < 0) return pilots;
        int rosterStart = IndexOfAscii(data, "PilotRoster\0", rmStart);
        if (rosterStart > rmStart) rmStart = rosterStart;
        // Issue/bug is: PilotsForHire sits right after PilotRoster and caused recruiting-center pilots to show up in the hired roster.
        // Solution is: stop parsing at PilotsForHire so only hired pilots are loaded.
        int rmEnd = IndexOfAscii(data, "PilotsForHire\0", rmStart);
        if (rmEnd < rmStart) rmEnd = IndexOfAscii(data, "/Script/MechWarrior.MWToiModel\0", rmStart);
        if (rmEnd < rmStart) rmEnd = Math.Min(data.Length, rmStart + 128000);

        int searchPos = rmStart;
        int idx = 0;
        while (searchPos < rmEnd && idx < 128)
        {
            int ssPos = IndexOfAscii(data, "PilotSkillSet\0", searchPos);
            if (ssPos < 0 || ssPos >= rmEnd) break;

            string callsign = ExtractPilotNameBefore(data, Math.Max(rmStart, ssPos - 2400), ssPos, idx);
            int p = ssPos + "PilotSkillSet\0".Length + 17; // 16-byte guid + 1-byte flag

            var pilot = new SavePilotDto
            {
                Index = idx,
                Callsign = callsign,
                IsPlayer = idx == 0 || callsign.Equals("MASON", StringComparison.OrdinalIgnoreCase)
            };

            for (int k = 0; k < 10 && p < rmEnd - 4; k++)
            {
                string skName = ReadFString(data, ref p);
                if (string.IsNullOrEmpty(skName) || skName == "None") break;
                string skType = ReadFString(data, ref p);
                if (skType != "StructProperty" || p + 8 > rmEnd) break;
                ulong sz = BitConverter.ToUInt64(data, p); p += 8;
                _ = ReadFString(data, ref p); // PilotSkill
                p += 17;
                int subEnd = Math.Min(rmEnd, p + (int)sz);
                var skDto = ReadPilotSkillSubStruct(data, p, subEnd);
                AssignPilotSkill(pilot, skName, skDto);
                p = subEnd;
            }

            pilots.Add(pilot);
            idx++;
            searchPos = p;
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

        int rmStart = IndexOfAscii(output, "/Script/MechWarrior.MWRosterModel\0", 0);
        if (rmStart < 0) return;
        int rosterStart = IndexOfAscii(output, "PilotRoster\0", rmStart);
        if (rosterStart > rmStart) rmStart = rosterStart;
        // Issue/bug is: unbounded patching could walk into PilotsForHire recruiting entries.
        // Solution is: cap the patch range before PilotsForHire.
        int rmEnd = IndexOfAscii(output, "PilotsForHire\0", rmStart);
        if (rmEnd < rmStart) rmEnd = IndexOfAscii(output, "/Script/MechWarrior.MWToiModel\0", rmStart);
        if (rmEnd < rmStart) rmEnd = Math.Min(output.Length, rmStart + 128000);

        int searchPos = rmStart;
        int idx = 0;
        while (searchPos < rmEnd && idx < 128)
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
                            if (q < subEnd) output[q] = (byte)Math.Clamp(targetSk.Cap, 1, 20);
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

    private static (bool CantinasLocked, List<string> UnlockedTraits) ParseCantinaState(byte[] data)
    {
        bool locked = true;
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

    public static bool IsMw5Running()
    {
        try
        {
            return Process.GetProcessesByName("MechWarrior-Win64-Shipping").Length > 0
                || Process.GetProcessesByName("MW5Mercs").Length > 0;
        }
        catch { return false; }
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

            var root = JObject.Parse(File.ReadAllText(campaignJson, Encoding.UTF8));
            if (root["Saves"] is not JArray saves) return;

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
            if (origEntry == null) return;

            var bakEntry = (JObject)origEntry.DeepClone();
            bakEntry["SaveFileName"] = bakStem;
            string origName = origEntry["Name"]?.Value<string>() ?? origStem;
            if (origName.EndsWith("_Backup", StringComparison.OrdinalIgnoreCase))
                origName = origName[..^"_Backup".Length];
            bakEntry["Name"] = origName + "_Backup";

            if (existingBakIdx >= 0) saves[existingBakIdx] = bakEntry;
            else saves.Insert(Math.Min(origIdx + 1, saves.Count), bakEntry);

            string tmpJson = campaignJson + ".tmp_write";
            File.WriteAllText(tmpJson, root.ToString(Formatting.Indented), Encoding.UTF8);
            File.Move(tmpJson, campaignJson, overwrite: true);
        }
        catch { }
    }

    private static string CreateBackupAndWriteAtomically(string savePath, byte[] output, bool skipBackup = false)
    {
        EnsureSaveWritable(savePath);

        // Issue/bug is: writing timestamped .bak_*.sav files on every save or mech edit created a stack of backup saves in-game.
        // Solution is: keep one single <SaveName>_Backup.sav per save (named "<InGameName>_Backup" in Campaign.json) and snapshot once per loaded editing session.
        string backupPath = GetSingleBackupPath(savePath);
        if (!skipBackup && !Path.GetFullPath(savePath).Equals(Path.GetFullPath(backupPath), StringComparison.OrdinalIgnoreCase))
        {
            string fullKey = Path.GetFullPath(savePath);
            bool needSnapshot;
            lock (SessionBackupLock)
            {
                needSnapshot = SessionBackedUpSaves.Add(fullKey) || !File.Exists(backupPath);
            }
            if (needSnapshot)
            {
                File.Copy(savePath, backupPath, overwrite: true);
                SyncBackupInCampaignJson(savePath, backupPath);
            }
        }

        string tmpPath = savePath + ".tmp_write";
        try
        {
            File.WriteAllBytes(tmpPath, output);
            Exception? lastEx = null;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    File.Move(tmpPath, savePath, overwrite: true);
                    return backupPath;
                }
                catch (IOException ex)
                {
                    lastEx = ex;
                    Thread.Sleep(150);
                }
            }
            throw new IOException("Could not replace save file because Windows or MechWarrior 5 locked it. Your original save and backup are untouched.", lastEx);
        }
        finally
        {
            try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
        }
    }

    private static SaveCampaignProgressDto ParseCampaignProgress(byte[] data, bool cantinasLocked)
    {
        var dto = new SaveCampaignProgressDto();
        var curDt = new DateTime(3015, 1, 1, 0, 0, 0, DateTimeKind.Utc);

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
                if (daysToTrigger <= 180)
                {
                    urgency = "Approaching";
                    summary = $"APPROACHING SOON ({daysToTrigger} days away)! Finish Mech refits and avoid long StarMap jumps so you do not miss {title}.";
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
                Countdown = countdown, Urgency = urgency, Summary = summary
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

        foreach (string fp in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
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

    public static string RestoreBackup(string savePath, string backupPath)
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

        EnsureSaveWritable(savePath);
        byte[] restoredBytes = File.ReadAllBytes(backupPath);
        return CreateBackupAndWriteAtomically(savePath, restoredBytes, skipBackup: true);
    }

    public static int PruneOldBackups(string savePath, int keepLatest = 0)
    {
        if (string.IsNullOrWhiteSpace(savePath)) return 0;
        string? dir = Path.GetDirectoryName(savePath);
        string stem = Path.GetFileNameWithoutExtension(savePath);
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return 0;

        // Issue/bug is: old v1.0.0/v1.0.1 timestamped .bak_*.sav files stayed behind in SaveGames and showed up in MW5.
        // Solution is: remove all legacy .bak_*.sav and .sav.bak files while keeping the single <SaveName>_Backup.sav intact.
        var files = Directory.GetFiles(dir, $"{stem}.bak_*.sav", SearchOption.TopDirectoryOnly)
            .Select(f => new FileInfo(f))
            .ToList();
        string legacySavBak = Path.Combine(dir, $"{stem}.sav.bak");
        if (File.Exists(legacySavBak)) files.Add(new FileInfo(legacySavBak));

        int deleted = 0;
        foreach (var fi in files)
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
        int n = BitConverter.ToInt32(buf, pos); pos += 4;
        if (n == 0) return "";
        if (n > 0) { string s = Encoding.UTF8.GetString(buf, pos, Math.Max(0, n - 1)); pos += n; return s; }
        int chars = -n; string u = Encoding.Unicode.GetString(buf, pos, Math.Max(0, chars * 2 - 2)); pos += chars * 2; return u;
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
        "cheat", "yaml", "yaw", "yaec", "yalm", "yasv", "clan", "dataasset", "loadout"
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
                if (scanning || Volatile.Read(ref ActiveSseClients) > 0)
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
                ScanProgressState snap;
                lock (ScanLock) { snap = JsonConvert.DeserializeObject<ScanProgressState>(JsonConvert.SerializeObject(CurrentScan))!; }
                WriteJson(ctx.Response, 200, snap);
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
                var (picked, err) = OpenWindowsFileDialog(req["title"]?.Value<string>() ?? "Select MW5 Save File (.sav)", req["initialPath"]?.Value<string>() ?? GetDefaultSaveGamesDir(), "MW5 Save Files (*.sav)|*.sav|All Files (*.*)|*.*");
                WriteJson(ctx.Response, 200, new { path = picked ?? "", cancelled = string.IsNullOrWhiteSpace(picked), error = err ?? "" });
                return;
            }
            if (method == "GET" && path == "/api/saves")
            {
                WriteJson(ctx.Response, 200, ListRecentSaves());
                return;
            }
            if (method == "POST" && path == "/api/save/load")
            {
                var req = ParseJObjectOrEmpty(ReadBody(ctx.Request));
                WriteJson(ctx.Response, 200, Mw5SaveService.LoadSave(req["savePath"]?.Value<string>() ?? ""));
                return;
            }
            if (method == "POST" && path == "/api/save/write")
            {
                var req = JsonConvert.DeserializeObject<SaveWriteRequest>(ReadBody(ctx.Request)) ?? throw new InvalidDataException("Invalid save write payload.");
                var r = Mw5SaveService.WriteSave(req);
                WriteJson(ctx.Response, 200, new { saved = true, backupPath = r.BackupPath, weaponCount = r.WeaponCount, equipmentCount = r.EquipmentCount, cbills = r.Cbills, factionsUpdated = r.FactionsUpdated });
                return;
            }
            if (method == "POST" && path == "/api/save/add-mech")
            {
                var req = JsonConvert.DeserializeObject<AddMechRequest>(ReadBody(ctx.Request)) ?? throw new InvalidDataException("Invalid add-mech payload.");
                // Issue/bug is: adding full Active Bay mechs bypasses YAML engine spawning and causes missing-engine errors.
                // Solution is: force stripped Cold Storage adds.
                req.Stripped = true;
                var bp = ExtractStockMechBlueprintFromPaks(req);
                var r = Mw5SaveService.AddStockMechToSave(req.SavePath, bp, preferActiveBay: false);
                WriteJson(ctx.Response, 200, new
                {
                    added = true,
                    mechAssetId = req.MechAssetId,
                    backupPath = r.BackupPath,
                    location = r.Location
                });
                return;
            }
            if (method == "POST" && path == "/api/save/move-mech")
            {
                var req = JsonConvert.DeserializeObject<MoveMechRequest>(ReadBody(ctx.Request)) ?? throw new InvalidDataException("Invalid move-mech payload.");
                bool toActive = string.Equals(req.TargetMode, "active", StringComparison.OrdinalIgnoreCase);
                var r = Mw5SaveService.MoveMechBayInPlace(req.SavePath, req.GuidHex, toActive);
                WriteJson(ctx.Response, 200, new { moved = true, backupPath = r.BackupPath, location = r.Location, baySlot = r.BaySlot });
                return;
            }
            if (method == "POST" && path == "/api/save/delete-mech")
            {
                var req = JsonConvert.DeserializeObject<DeleteMechRequest>(ReadBody(ctx.Request)) ?? throw new InvalidDataException("Invalid delete-mech payload.");
                var r = Mw5SaveService.DeleteMechFromSave(req.SavePath, req.GuidHex);
                WriteJson(ctx.Response, 200, new { deleted = true, backupPath = r.BackupPath, removedAssetId = r.RemovedAssetId });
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
                string safetyBak = Mw5SaveService.RestoreBackup(req["savePath"]?.Value<string>() ?? "", req["backupPath"]?.Value<string>() ?? "");
                WriteJson(ctx.Response, 200, new { restored = true, safetyBackup = safetyBak });
                return;
            }
            if (method == "POST" && path == "/api/save/prune-backups")
            {
                var req = ParseJObjectOrEmpty(ReadBody(ctx.Request));
                int keep = req["keepLatest"]?.Value<int?>() ?? 3;
                int deleted = Mw5SaveService.PruneOldBackups(req["savePath"]?.Value<string>() ?? "", keep);
                WriteJson(ctx.Response, 200, new { deleted });
                return;
            }
            if (method == "POST" && path == "/api/scan")
            {
                var req = JsonConvert.DeserializeObject<ScanRequest>(ReadBody(ctx.Request)) ?? new ScanRequest();
                lock (ScanLock)
                {
                    if (CurrentScan.Running) { WriteJson(ctx.Response, 409, new { error = "A scan is already running." }); return; }
                    CurrentScan = new ScanProgressState { Running = true, Done = false, Mode = req.Incremental ? "Delta" : "Full", Phase = "Starting scan..." };
                }
                _ = Task.Run(() => ExecuteScanJob(req));
                WriteJson(ctx.Response, 202, new { started = true });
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
            if (root["entries"] is JArray arr)
            {
                entries = arr.ToObject<List<CatalogEntry>>() ?? new List<CatalogEntry>();
            }
        }
        catch { }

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
                        catalog[$"{e.Category}:{e.ItemId}"] = e;
                    }
                }
            }
            else
            {
                foreach (var job in jobs) newFingerprints[job.Label] = job.Fingerprint;
                jobsToScan = jobs;
            }

            lock (ScanLock)
            {
                CurrentScan.TotalSources = jobsToScan.Count;
                CurrentScan.SkippedUnchanged = skipped;
                CurrentScan.ItemsFound = catalog.Count;
                CurrentScan.Phase = req.Incremental
                    ? (jobsToScan.Count == 0 ? "All mods up to date (0 changed)" : $"Delta scanning {jobsToScan.Count} new/updated mod(s)...")
                    : "Scanning .pak archives...";
            }

            int completed = 0;
            foreach (var job in jobsToScan)
            {
                lock (ScanLock)
                {
                    CurrentScan.CurrentSource = job.Label;
                    CurrentScan.CompletedSources = completed;
                }

                ScanDirectory(job.Dir, job.Label, catalog, rawKeysById, warnings);
                completed++;

                lock (ScanLock)
                {
                    CurrentScan.CompletedSources = completed;
                    CurrentScan.ItemsFound = catalog.Count;
                    CurrentScan.WarningCount = warnings.Count;
                }
            }

            lock (ScanLock) { CurrentScan.Phase = "Writing mw5_catalog.json..."; }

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
                sourceFingerprints = newFingerprints,
                warnings,
                entries = sortedEntries
            };

            File.WriteAllText(GetCatalogPath(), JsonConvert.SerializeObject(fullOutput, Formatting.Indented));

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
                CurrentScan.CompletedSources = jobsToScan.Count;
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

        return new { appVersion = "Bay9 v1.0.2 (MW5 Mod Scanner + Native Save Editor)", hasCachedCatalog = hasCached, cachedCount, cachedAt, platforms };
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    // Issue/bug is: placing the WinForms owner window at (-32000, -32000) caused FolderBrowserDialog and OpenFileDialog to open off-screen or behind the browser, and empty catch blocks hid failures.
    // Solution is: use a centered transparent TopMost owner window with SetForegroundWindow, enable visual styles, and return any dialog error cleanly.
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

    private static System.Windows.Forms.Form CreateDialogOwner()
    {
        var owner = new System.Windows.Forms.Form
        {
            TopMost = true,
            Opacity = 0.0,
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.None,
            StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen,
            Size = new System.Drawing.Size(1, 1),
            ShowInTaskbar = false
        };
        owner.Show();
        owner.Activate();
        SetForegroundWindow(owner.Handle);
        return owner;
    }

    private static (string? Path, string? Error) OpenWindowsFolderDialog(string title, string initialPath)
    {
        string? result = null;
        string? error = null;
        var t = new Thread(() =>
        {
            try
            {
                EnsureVisualStylesOnce();
                using var owner = CreateDialogOwner();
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
                if (dlg.ShowDialog(owner) == System.Windows.Forms.DialogResult.OK)
                {
                    result = dlg.SelectedPath;
                }
                owner.Close();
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
        var t = new Thread(() =>
        {
            try
            {
                EnsureVisualStylesOnce();
                using var owner = CreateDialogOwner();
                using var dlg = new System.Windows.Forms.OpenFileDialog
                {
                    Title = title,
                    Filter = filter,
                    RestoreDirectory = true,
                    AutoUpgradeEnabled = true,
                    CheckFileExists = true
                };
                if (!string.IsNullOrWhiteSpace(initialDir) && Directory.Exists(initialDir))
                {
                    dlg.InitialDirectory = initialDir;
                }
                if (dlg.ShowDialog(owner) == System.Windows.Forms.DialogResult.OK)
                {
                    result = dlg.FileName;
                }
                owner.Close();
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

    private static void ScanDirectory(string directory, string sourceMod, Dictionary<string, CatalogEntry> catalog, Dictionary<string, List<string>> rawKeysById, List<string> warnings)
    {
        Console.Write($"Scanning [{sourceMod}]... ");
        int addedOrUpdated = 0;
        try
        {
            using var provider = new DefaultFileProvider(directory, SearchOption.AllDirectories, false, new VersionContainer(EGame.GAME_UE4_26));
            provider.Initialize();
            provider.SubmitKey(new FGuid(), new FAesKey(ZeroAesKey));
            try { provider.LoadLocalization(ELanguage.English); } catch { }

            var candidatePaths = provider.Files.Keys.Where(k => k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase)).Where(IsCandidateAssetPath).ToList();
            foreach (string assetPath in candidatePaths)
            {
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
                        var entry = new CatalogEntry { ItemId = itemId, Category = category, AssetType = exportType, DisplayName = displayName, Description = ExtractFirstText(propertyScopes, DescriptionKeys), SourceMod = sourceMod, AssetPath = assetPath, Stats = extractedStats };
                        string dedupeKey = $"{category}:{itemId}";
                        catalog[dedupeKey] = entry;
                        if (propertyScopes.Count > 0) rawKeysById[dedupeKey] = CollectDebugKeys(props);
                        addedOrUpdated++;
                    }
                }
                catch { }
            }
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
                using var provider = new DefaultFileProvider(dir, SearchOption.AllDirectories, false, new VersionContainer(EGame.GAME_UE4_26));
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

    private static string? ClassifyCategory(string exportType, string assetPath)
    {
        string t = exportType.ToLowerInvariant(), p = assetPath.ToLowerInvariant();
        if (!t.Contains("dataasset", StringComparison.Ordinal) && !t.Contains("mw", StringComparison.Ordinal) && !p.EndsWith("_mda.uasset", StringComparison.Ordinal)) return null;
        if (t.Contains("ammo", StringComparison.Ordinal) || p.Contains("ammoequipment", StringComparison.Ordinal)) return "Ammo";
        if (t.Contains("weapon", StringComparison.Ordinal)) return "Weapons";
        if (t.Contains("mechtraitdataasset", StringComparison.Ordinal)) return "CantinaUpgrades";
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

    private static string ReadBody(HttpListenerRequest req) { using var sr = new StreamReader(req.InputStream, req.ContentEncoding ?? Encoding.UTF8); return sr.ReadToEnd(); }
    private static void WriteJson(HttpListenerResponse res, int status, object payload) => WriteResponse(res, status, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(payload)));
    private static void WriteResponse(HttpListenerResponse res, int status, string contentType, byte[] bytes)
    {
        res.StatusCode = status; res.ContentType = contentType; res.ContentLength64 = bytes.Length;
        res.OutputStream.Write(bytes, 0, bytes.Length); res.OutputStream.Close();
    }
}