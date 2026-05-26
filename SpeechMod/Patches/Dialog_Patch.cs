using System.Reflection;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Localization;
using Kingmaker.UI.MVVM._VM.Dialog.Dialog;
#if DEBUG
using UnityEngine;
#endif

namespace SpeechMod.Patches;

[HarmonyPatch(typeof(DialogVM), "HandleOnCueShow")]
public static class Dialog_Patch
{
    public static void Postfix()
    {
        if (!Main.Enabled)
            return;

#if DEBUG
        Debug.Log($"{nameof(DialogVM)}_HandleOnCueShow_Postfix");
#endif

        if (!Main.Settings.AutoPlay)
        {
#if DEBUG
            Debug.Log($"{nameof(DialogVM)}: AutoPlay is disabled!");
#endif
            return;
        }

        var key = Game.Instance?.DialogController?.CurrentCue?.Text?.Key;
        if (string.IsNullOrWhiteSpace(key))
            key = Game.Instance?.DialogController?.CurrentCue?.Text?.Shared?.String?.Key;

        if (string.IsNullOrWhiteSpace(key))
            return;

        // Stop playing and don't play if the dialog is voice acted.
        if (!Main.Settings.AutoPlayIgnoreVoice && !string.IsNullOrWhiteSpace(LocalizationManager.SoundPack?.GetText(key, false)))
        {
            Main.Speech.Stop();
            return;
        }

        // Send the spoken dialogue text.
        Main.Speech.SpeakDialog(Game.Instance?.DialogController?.CurrentCue?.DisplayText, 0.5f);

        // Also send the cue's action/description text (the gray italic line —
        // "He sighs.", "She crosses her arms.", etc.) via reflection so we don't
        // collide with engine extension methods named Description.
        // The Python server logs it with a distinct marker; no TTS yet.
        try
        {
            var cue = Game.Instance?.DialogController?.CurrentCue;
            if (cue == null) return;

            // Try common field/property names for the action text.
            string descText = null;
            foreach (var name in new[] { "Description", "m_Description" })
            {
                var prop = cue.GetType().GetProperty(name,
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (prop != null)
                {
                    var val = prop.GetValue(cue);
                    descText = val?.ToString();
                    if (!string.IsNullOrWhiteSpace(descText)) break;
                }
                var field = cue.GetType().GetField(name,
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null)
                {
                    var val = field.GetValue(cue);
                    descText = val?.ToString();
                    if (!string.IsNullOrWhiteSpace(descText)) break;
                }
            }

            if (!string.IsNullOrWhiteSpace(descText))
            {
                var speaker = Game.Instance?.DialogController?.CurrentSpeaker?.CharacterName ?? "";
                Main.Speech.SpeakAction(descText, speaker);
            }
        }
        catch { /* field not found or inaccessible — silently skip */ }
    }
}
