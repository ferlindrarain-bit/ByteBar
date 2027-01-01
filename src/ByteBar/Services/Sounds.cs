namespace ByteBar.Services;

/// <summary>Suara pengingat dari suara sistem Windows, sesuai pilihan di Pengaturan.</summary>
public static class Sounds
{
    public static uint Code(string tone) => tone switch
    {
        "Ding" => 0x40,       // SystemAsterisk
        "Peringatan" => 0x10, // SystemHand
        "Pelan" => 0x0,       // Default Beep
        _ => 0x30,            // SystemExclamation
    };

    /// <summary>Bunyikan suara pengingat. force = bunyikan walau suara pengingat dimatikan (pratinjau di Pengaturan).</summary>
    public static void Reminder(bool force = false)
    {
        if (!force && !Settings.Current.ReminderSound) return;
#if WINDOWS
        Native.MessageBeep(Code(Settings.Current.ReminderTone));
#endif
    }
}
