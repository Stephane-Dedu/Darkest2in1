using System;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>A selected campaign and its destination belong together; failed loads must retain neither.</summary>
public sealed class CampaignSaveSlot
{
    public SaveFile Save { get; set; }
    public string Path { get; private set; }
    public Exception SaveFailure { get; private set; }

    public void Clear() { Save = null; Path = null; SaveFailure = null; }

    public void Select(string path)
    {
        Clear();
        var loaded = SaveFile.Load(path);
        Save = loaded; Path = path;
    }

    /// <param name="put">Takes the path and the text to the disk; null: here and now.</param>
    public bool Persist(Action beforeSave = null, Action<string, string> put = null)
    {
        try
        {
            beforeSave?.Invoke();
            if (Save == null) return false;
            (put ?? SaveFile.Put)(Path, Save.ToJson());
            SaveFailure = null;
            return true;
        }
        catch (Exception error) { SaveFailure = error; return false; }
    }
}
