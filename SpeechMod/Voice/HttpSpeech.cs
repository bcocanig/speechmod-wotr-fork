using System;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Kingmaker;
using Kingmaker.Blueprints;

namespace SpeechMod.Voice;

/// <summary>
/// Sends the exact in-game text + speaker to the local WOTR Voice Server
/// (Python / Chatterbox + harvested character voices) instead of using SAPI.
/// Fire-and-forget POSTs so the game thread never blocks.
/// </summary>
public class HttpSpeech : ISpeech
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(5) };
    public static string BaseUrl = "http://127.0.0.1:5111";

    // Strip Unity rich-text tags (<color=...>, <b>, <i>, <link ...>, etc.)
    private static readonly Regex TagRe = new Regex("<[^>]+>", RegexOptions.Compiled);
    private static string StripTags(string s) =>
        string.IsNullOrEmpty(s) ? "" : TagRe.Replace(s, " ").Trim();

    private static string Esc(string s) =>
        (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ").Replace("\r", " ").Replace("\t", " ");

    private static void Post(string path, string json)
    {
        Task.Run(async () =>
        {
            try
            {
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                await Client.PostAsync(BaseUrl + path, content);
            }
            catch (Exception e)
            {
                Main.Logger?.Log($"[HttpSpeech] POST {path} failed: {e.Message}");
            }
        });
    }

    public void SpeakDialog(string text, float delay = 0f)
    {
        text = StripTags(text);
        if (string.IsNullOrWhiteSpace(text)) return;
        string speaker = "";
        string vtype = "narrator";
        try
        {
            var sp = Game.Instance?.DialogController?.CurrentSpeaker;
            if (sp != null)
            {
                speaker = sp.CharacterName ?? "";
                if (sp.IsMainCharacter)
                    vtype = "protagonist";
                else
                    vtype = sp.Gender switch
                    {
                        Gender.Female => "female",
                        Gender.Male => "male",
                        _ => "narrator"
                    };
            }
        }
        catch (Exception e)
        {
            Main.Logger?.Log($"[HttpSpeech] speaker lookup: {e.Message}");
        }
        Post("/speak",
            $"{{\"text\":\"{Esc(text)}\",\"speaker\":\"{Esc(speaker)}\",\"voice_type\":\"{vtype}\",\"kind\":\"speech\"}}");
    }

    public void Speak(string text, float delay = 0f) =>
        Post("/speak", $"{{\"text\":\"{Esc(StripTags(text))}\",\"voice_type\":\"narrator\",\"kind\":\"narration\"}}");

    public void SpeakAs(string text, VoiceType voiceType, float delay = 0f) =>
        Post("/speak", $"{{\"text\":\"{Esc(StripTags(text))}\",\"voice_type\":\"{voiceType.ToString().ToLowerInvariant()}\"}}");

    public void SpeakPreview(string text, VoiceType voiceType) => SpeakAs(text, voiceType);

    public void Stop() => Post("/stop", "{}");

    /// <summary>
    /// Send a gray-text action cue (e.g. "He sighs.", "She crosses her arms.").
    /// Logged with a distinct marker on the Python side; not synthesised yet.
    /// </summary>
    public void SpeakAction(string text, string speaker)
    {
        text = StripTags(text);
        if (string.IsNullOrWhiteSpace(text)) return;
        Post("/speak",
            $"{{\"text\":\"{Esc(text)}\",\"speaker\":\"{Esc(speaker ?? "")}\",\"kind\":\"action\"}}");
    }

    public bool IsSpeaking() => false;

    public string[] GetAvailableVoices() => new[] { "Remote#WOTR Voice Server (Chatterbox)" };

    public string GetStatusMessage() => $"WOTR Voice Server bridge -> {BaseUrl}";
}
