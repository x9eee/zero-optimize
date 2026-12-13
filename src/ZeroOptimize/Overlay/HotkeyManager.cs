using System.Windows.Input;
using System.Windows.Interop;
using ZeroOptimize.Core.Native;

namespace ZeroOptimize.Overlay;

/// <summary>Globale Tastenkombinationen (RegisterHotKey) - z. B. Overlay ein/aus.</summary>
public sealed class HotkeyManager : IDisposable
{
    public static HotkeyManager Instance { get; } = new();
    private HwndSource? _src;
    private readonly Dictionary<int, Action> _actions = new();
    private int _nextId = 0xB000;

    private void Ensure()
    {
        if (_src != null) return;
        _src = new HwndSource(new HwndSourceParameters("ZeroHotkeys") { Width = 0, Height = 0, WindowStyle = 0 });
        _src.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
        {
            if (msg == Win32.WM_HOTKEY && _actions.TryGetValue(w.ToInt32(), out var a)) { handled = true; try { a(); } catch (Exception ex) { Log.Warn("Hotkey-Aktion: " + ex.Message); } }
            return IntPtr.Zero;
        });
    }

    public static bool TryParse(string text, out uint mods, out uint vk)
    {
        mods = 0; vk = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        foreach (var part in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl": case "strg": case "control": mods |= 0x2; break;
                case "alt": mods |= 0x1; break;
                case "shift": case "umschalt": mods |= 0x4; break;
                case "win": mods |= 0x8; break;
                default:
                    if (Enum.TryParse<Key>(part, true, out var key)) vk = (uint)KeyInterop.VirtualKeyFromKey(key);
                    else return false;
                    break;
            }
        }
        return vk != 0;
    }

    /// <summary>Registriert eine Kombination. Gibt die ID zurueck oder -1, wenn sie belegt/ungueltig ist.</summary>
    public int Register(string combo, Action action)
    {
        Ensure();
        if (!TryParse(combo, out var mods, out var vk)) return -1;
        var id = _nextId++;
        if (!Win32.RegisterHotKey(_src!.Handle, id, mods | 0x4000 /*MOD_NOREPEAT*/, vk)) { Log.Warn($"Hotkey {combo} ist bereits belegt."); return -1; }
        _actions[id] = action;
        return id;
    }

    public void Unregister(int id)
    {
        if (id < 0 || _src == null) return;
        Win32.UnregisterHotKey(_src.Handle, id);
        _actions.Remove(id);
    }

    public void Dispose()
    {
        if (_src == null) return;
        foreach (var id in _actions.Keys.ToList()) Win32.UnregisterHotKey(_src.Handle, id);
        _actions.Clear();
        _src.Dispose(); _src = null;
    }
}
