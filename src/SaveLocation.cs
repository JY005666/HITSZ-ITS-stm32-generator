using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

internal static class SaveLocation
{
    private const string Key = @"HKEY_CURRENT_USER\Software\ITS-STM32";
    private const string Value = "LastDirectory";

    internal static string Restore()
    {
        try
        {
            string saved = Registry.GetValue(Key, Value, null) as string;
            if (Directory.Exists(saved)) return ProjectGenerator.NormalizeDirectory(saved);
        }
        catch (ArgumentException) { }
        catch (IOException) { }
        catch (NotSupportedException) { }
        catch (SecurityException) { }
        catch (UnauthorizedAccessException) { }
        return Environment.CurrentDirectory;
    }

    internal static bool TryRemember(string path)
    {
        try
        {
            string fullPath = ProjectGenerator.NormalizeDirectory(path);
            if (!Directory.Exists(fullPath)) return false;
            Registry.SetValue(Key, Value, fullPath, RegistryValueKind.String);
            return true;
        }
        catch (ArgumentException) { }
        catch (IOException) { }
        catch (NotSupportedException) { }
        catch (SecurityException) { }
        catch (UnauthorizedAccessException) { }
        return false;
    }
}
