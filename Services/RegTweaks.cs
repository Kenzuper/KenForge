using System;
using System.Linq;
using Microsoft.Win32;

namespace KenForge.Services;

// Semua tweak registry ada di HKEY_CURRENT_USER. Nilai asli dicatat sekali
// sebelum diubah, sehingga RestoreAll bisa mengembalikannya persis.
internal static class RegTweaks
{
    public static void Set(AppState st, string subKey, string name, object value)
    {
        string id = subKey + "|" + name;
        using var key = Registry.CurrentUser.CreateSubKey(subKey, true);
        if (!st.RegBackup.ContainsKey(id))
        {
            object? old = key.GetValue(name);
            if (old is int i) st.RegBackup[id] = "D:" + i;
            else if (old is string s) st.RegBackup[id] = "S:" + s;
            else st.RegBackup[id] = "N";
        }
        key.SetValue(name, value, value is int ? RegistryValueKind.DWord : RegistryValueKind.String);
    }

    public static int RestoreAll(AppState st)
    {
        int n = 0;
        foreach (var kv in st.RegBackup.ToList())
        {
            var parts = kv.Key.Split('|', 2);
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(parts[0], true);
                if (kv.Value == "N") key.DeleteValue(parts[1], false);
                else if (kv.Value.StartsWith("D:")) key.SetValue(parts[1], int.Parse(kv.Value.Substring(2)), RegistryValueKind.DWord);
                else if (kv.Value.StartsWith("S:")) key.SetValue(parts[1], kv.Value.Substring(2), RegistryValueKind.String);
                n++;
            }
            catch { }
        }
        st.RegBackup.Clear();
        return n;
    }
}
