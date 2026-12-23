using System;
using System.IO;
using UnityEngine;

[Serializable]
internal sealed class JourneySave
{
    public const int ManualSlots = 3;
    public int version;
    public long utcTicks;
    public Vector3 player, pet;
    public float facing, yaw, pitch, petFacing;
    public bool flying, sprint, village, swimming;
    public string[] items;
    public int visits;

    // A scene change consumes this once. Unity can keep statics between play sessions.
    internal static JourneySave Pending;
    static string directory;
    internal static string ReviewRoot { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession()
    {
        Pending = null;
        // Only the explicit release check is allowed to select a prepared test directory.
        ReviewRoot = null;
#if UNITY_EDITOR
        ReviewRoot = UnityEditor.SessionState.GetString("HiddenVillage.Review", "");
        UnityEditor.SessionState.EraseString("HiddenVillage.Review");
        if (string.IsNullOrEmpty(ReviewRoot)) ReviewRoot = null;
#else
        var args = Environment.GetCommandLineArgs();
        int check = Array.IndexOf(args, "-hv-check-3b");
        if (check >= 0 && check + 1 < args.Length && Path.IsPathRooted(args[check + 1]))
        {
            string root = Path.GetFullPath(args[check + 1]);
            if (Path.GetFileName(root).StartsWith("Run3B-", StringComparison.Ordinal)
                && File.Exists(Path.Combine(root, "ScratchSaves", "Village", "autosave.json"))
                && File.Exists(Path.Combine(root, "characters.txt"))) ReviewRoot = root;
        }
#endif
        directory = ReviewRoot == null ? Path.Combine(Application.persistentDataPath, "MistJourney", "Saves") : Path.Combine(ReviewRoot, "ScratchSaves");
    }

    static string FileName(int slot)
    {
        directory ??= Path.Combine(Application.persistentDataPath, "MistJourney", "Saves");
        return Path.Combine(directory, slot == 0 ? "autosave.json" : $"slot-{slot}.json");
    }

    // New positions are in village space. Keep legacy files readable and untouched.
    static string VillageFile(int slot) => Path.Combine(Path.GetDirectoryName(FileName(slot)), "Village", Path.GetFileName(FileName(slot)));
    static string ReadPath(int slot)
    {
        string villagePath = VillageFile(slot);
        return File.Exists(villagePath) ? villagePath : FileName(slot);
    }

    public static bool Exists(int slot) => File.Exists(ReadPath(slot));

    public static bool HasSaves()
    {
        for (int slot = 0; slot <= ManualSlots; slot++)
            if (Exists(slot)) return true;
        return false;
    }

    public static JourneySave Read(int slot)
    {
        if (!Exists(slot)) return null;
        try
        {
            var data = JsonUtility.FromJson<JourneySave>(File.ReadAllText(ReadPath(slot)));
            if (data == null || data.version != 1 || data.utcTicks <= 0 || data.utcTicks > DateTime.MaxValue.Ticks ||
                data.items == null || data.items.Length > 15 || Array.Exists(data.items, string.IsNullOrEmpty) ||
                !float.IsFinite(data.player.sqrMagnitude + data.pet.sqrMagnitude + data.facing +
                                data.yaw + data.pitch + data.petFacing)) return null;
            return data;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
        {
            return null;
        }
    }

    public bool Write(int slot)
    {
        version = 1;
        utcTicks = DateTime.UtcNow.Ticks;
        string path = village ? VillageFile(slot) : FileName(slot);
        string temp = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(temp, JsonUtility.ToJson(this, true));
            // Keep the old file intact until the new one has been fully written.
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            Debug.LogWarning($"Could not save the journey: {ex.Message}");
            return false;
        }
    }
}
