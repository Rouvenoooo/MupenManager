using MupenManager.Core;

namespace MupenManager.UI;

public sealed partial class MainForm
{
    private TutorialOverlay? _tutorialOverlay;

    private void StartTutorial()
    {
        if (_tutorialOverlay is not null) return;
        var overlay = new TutorialOverlay(BuildTutorialSteps())
        {
            Dock = DockStyle.Fill,
            Name = "tutorialOverlay",
        };
        overlay.Finished += skipped => EndTutorial(overlay, skipped);
        _tutorialOverlay = overlay;
        Controls.Add(overlay);
        overlay.BringToFront();
        overlay.Start();
    }

    private void EndTutorial(TutorialOverlay overlay, bool skipped)
    {
        if (!ReferenceEquals(_tutorialOverlay, overlay)) return;
        _tutorialOverlay = null;
        _cfg.TutorialCompleted = true;
        _cfg.Save(_root);
        SetStatus(skipped ? "Tutorial übersprungen." : "Tutorial abgeschlossen.", Theme.Good);

        void Cleanup()
        {
            if (Controls.Contains(overlay)) Controls.Remove(overlay);
            overlay.Dispose();
        }

        if (IsHandleCreated && !IsDisposed) BeginInvoke((Action)Cleanup);
        else Cleanup();
    }

    private IReadOnlyList<TutorialStep> BuildTutorialSteps()
    {
        Control? InPage(string name) =>
            _pageHost.Controls.Find(name, true).OfType<Control>().FirstOrDefault();

        return new List<TutorialStep>
        {
            new(
                "Navigation / Seitenleiste",
                "Links erreichst du alle Bereiche: Library, Emulator, M64s, Savestates, Bruteforcer, Splicer und Input-Editor – dazu Downloads, Lua-Skripte, Tools, Docs und Config. Ein Klick wechselt die Seite; der aktive Bereich ist farbig markiert.",
                null,
                () => new Control?[] { _rail }),
            new(
                "Emulator Download",
                "Hier lädst du Mupen64 mit einem Klick herunter: Stable oder Nightly in der Liste wählen, dann „Download latest“. Mit „Use for launch“ legst du fest, welcher Host der Launch-Button oben rechts startet, „Start Mupen“ startet den Host direkt und „Open folder“ öffnet den Installationsordner.",
                () => SelectCategory("download"),
                () => new Control?[] { InPage("downloadButtons") }),
            new(
                "Library & Launch",
                "„Scan ROM folder“ sucht N64-ROMs im eingestellten Ordner, „Add ROM“ fügt eine einzelne Datei hinzu und „Download covers“ holt fehlende Cover automatisch. Ein Doppelklick auf eine Spielkarte oder „Launch“ startet das Spiel in Mupen64.",
                () => SelectCategory("library"),
                () => new Control?[] { InPage("pageToolbar") }),
            new(
                "M64s, Header & Savestates",
                "Die Movie-Liste erkennt das passende ROM automatisch aus dem .m64-Header. „Read-Only“ schützt das Movie beim Öffnen; Auto-Fast-Forward bis Frame X und der 2-Minuten-Autosave (5 Slots) liegen im Tab „TAS Start“. Rechts bearbeitest du Header, verknüpfte Savestates und Auto-Saves; „Als MP4 exportieren“ rendert ein Video.",
                () => SelectCategory("movies"),
                () => new Control?[] { InPage("pageToolbar") }),
            new(
                "Bruteforcer",
                "Start-Savestate und Ziel-Movie wählen, dann das Frame-Fenster FROM_FRAME bis TO_FRAME setzen: davor läuft der State unverändert, nur diese Frames werden mutiert. Anti-Bonk filtert Stürze heraus, Auto-Chaining hängt bessere Segmente an; „Inject record into .m64 (Replay mode)“ spielt die Kette ins Movie ein. Objective und Ziel-RNG-Index stehen links.",
                () => SelectCategory("bruteforcer"),
                () => new Control?[] { InPage("pageToolbar") }),
            new(
                "Splicer & Input-Editor",
                "Im Splicer baust du ein neues Movie aus dem Prefix von Movie A (bis InsertAt) und einem Frame-Bereich von Movie B (From..To) – so fügst du bessere Parts ein, ohne den Rest anzufassen. Der Input-Editor darunter zeigt jeden Frame als Zeile mit Buttons und Stick X/Y; Frames lassen sich einfügen, löschen und als neues .m64 speichern.",
                () => SelectCategory("splicer"),
                () => new Control?[] { _railButtons.GetValueOrDefault("splicer"), _railButtons.GetValueOrDefault("input-editor") }),
        };
    }
}
