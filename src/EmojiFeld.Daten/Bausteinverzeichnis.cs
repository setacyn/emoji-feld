using EmojiFeld.Anwendung;
using EmojiFeld.Anwendung.Ablaeufe;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Ablaeufe;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Daten;

/// <summary>
/// Setzt die Quellen zusammen: Vorlagen, eigene Dateien, verlinkte Dateien und die Texte an den Tasten.
/// Im Datenordner liest nur diese Klasse (samt ihren Quellen) Inhalte.
/// </summary>
/// <param name="ordner">Der Datenordner.</param>
/// <param name="aufgeloest">Löst „~/“ in Pfaden aus „bausteine.json“ auf.</param>
/// <param name="warne">Wohin Hinweise gehen.</param>
/// <param name="mitAblaeufen">Ob auch „.ablauf“-Dateien gelesen werden.</param>
public sealed class Bausteinverzeichnis(
    string ordner, Func<string, string> aufgeloest, Action<string> warne, bool mitAblaeufen = false)
    : IBausteinverzeichnis, IBausteininhalt, IAblaufinhalt
{
    internal string Ordner => ordner;

    private readonly BausteinDatei _datei = new(Path.Combine(ordner, "bausteine.json"), warne);
    private readonly Ordnerquelle _dateien = new(Path.Combine(ordner, "bausteine"), warne, mitAblaeufen);
    private Bausteineinstellungen? _einstellungen;
    private IReadOnlyList<Quelleneintrag>? _liste;
    private IReadOnlyList<(string Pfad, DateTime Zeit, long Laenge)> _verlinkt = [];
    private Dictionary<string, Quelleneintrag> _eintraege = [];
    private Bausteinbestand _bestand = Bausteinbestand.Leer;

    public Bausteinbestand Lies()
    {
        var einstellungen = _datei.Gelten();
        var liste = _dateien.Lies();

        var verlinkt = Verlinkte(einstellungen);

        if (!ReferenceEquals(einstellungen, _einstellungen) || !ReferenceEquals(liste, _liste)
            || !verlinkt.SequenceEqual(_verlinkt))
        {
            (_einstellungen, _liste, _verlinkt) = (einstellungen, liste, verlinkt);
            Baue(einstellungen, liste);
        }

        var hinweis = _datei.Hinweis ?? _dateien.Hinweis;

        if (_bestand.Hinweis != hinweis)
        {
            _bestand = _bestand with { Hinweis = hinweis };
        }

        return _bestand;
    }

    public Ergebnis<string> Lies(Baustein baustein)
    {
        if (!_eintraege.TryGetValue(baustein.Schluessel, out var eintrag))
        {
            return Ergebnis<string>.Schlecht("Diesen Baustein gibt es nicht mehr.");
        }

        var text = eintrag.Text();
        return text.Ok ? Textpruefung.Pruefe(text.Wert) : text;
    }

    public Ergebnis<Ablauf> LiesAblauf(Baustein baustein) =>
        _eintraege.GetValueOrDefault(baustein.Schluessel)?.Ablauf?.Invoke()
        ?? Ergebnis<Ablauf>.Schlecht("Diesen Ablauf gibt es nicht mehr.");

    private void Baue(Bausteineinstellungen einstellungen, IReadOnlyList<Quelleneintrag> dateien)
    {
        var eintraege = new Dictionary<string, Quelleneintrag>(StringComparer.Ordinal);

        foreach (var eintrag in Vorlagen.Alle.Concat(dateien).Concat(Verweise(einstellungen)))
        {
            eintraege.TryAdd(eintrag.Baustein.Schluessel, eintrag);
        }

        var tasten = Tasten(einstellungen, eintraege);

        foreach (var (schluessel, angaben) in einstellungen.Angaben ?? [])
        {
            if (angaben is not null && eintraege.TryGetValue(schluessel, out var eintrag))
            {
                var baustein = eintrag.Baustein with { Angaben = Zusammen(eintrag.Baustein.Angaben, angaben) };
                eintraege[schluessel] = eintrag with { Baustein = baustein };
            }
        }

        _eintraege = eintraege;
        _bestand = new Bausteinbestand(
            eintraege.ToDictionary(e => e.Key, e => e.Value.Baustein, StringComparer.Ordinal),
            new Belegungstafel(tasten));
    }

    // Verlinkte Dateien: die ganze Datei ist ein Baustein, Marken darin werden nicht gedeutet.
    private IEnumerable<Quelleneintrag> Verweise(Bausteineinstellungen einstellungen)
    {
        foreach (var verweis in einstellungen.Verweise ?? [])
        {
            if (verweis is not { Id.Length: > 0, Datei.Length: > 0 })
            {
                warne("Ein Verweis ohne „id“ oder „datei“ wird übergangen.");
                continue;
            }

            // Ein relativer Pfad zählt ab dem Datenordner.
            var pfad = Zielpfad(verweis.Datei);
            var baustein = new Baustein(
                "verweis:" + verweis.Id,
                verweis.Name ?? Path.GetFileNameWithoutExtension(pfad ?? verweis.Id),
                verweis.Kategorie ?? "Verweise",
                Herkunft.Verweis);

            Ergebnis<string> Lies()
            {
                if (pfad is null)
                {
                    return Ergebnis<string>.Schlecht("Der Pfad dieses Verweises ist unbrauchbar.");
                }

                var text = Textdatei.Lies(pfad);
                return text.Ok ? Ergebnis<string>.Gut(Textdatei.OhneEndumbruch(text.Wert)) : text;
            }

            yield return new(Quelleneintrag.MitAngaben(baustein.Gekappt(), Lies()), Lies, pfad);
        }
    }

    // Null, wenn daraus kein Pfad wird (etwa ein Nullzeichen): das trifft nur diesen Verweis.
    internal string? Zielpfad(string datei)
    {
        try
        {
            return Path.GetFullPath(aufgeloest(datei), Path.GetFullPath(ordner));
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException)
        {
            warne($"Ein Verweis hat einen unbrauchbaren Pfad: {e.GetType().Name}");
            return null;
        }
    }

    // Zeit und Größe der verlinkten Dateien: ändert sich eine, stimmen Zeilenzahl und Auszug nicht mehr.
    private List<(string Pfad, DateTime Zeit, long Laenge)> Verlinkte(Bausteineinstellungen einstellungen) =>
        (einstellungen.Verweise ?? [])
            .Where(v => v?.Datei is { Length: > 0 })
            .Select(v => Zielpfad(v!.Datei!))
            .OfType<string>()
            .Select(Dateistand.Von)
            .ToList();

    /// <summary>Die Datei hinter einem Baustein, zum Bearbeiten; null bei Vorlagen und Texttasten.</summary>
    internal string? Pfad(Baustein baustein) => _eintraege.GetValueOrDefault(baustein.Schluessel)?.Datei;

    /// <summary>Nach eigenem Schreiben: beim nächsten Lesen nicht auf Zeit und Größe verlassen.</summary>
    internal void Vergiss()
    {
        _datei.Vergiss();
        _dateien.Vergiss();
        (_einstellungen, _liste) = (null, null);
    }

    private Dictionary<Kuerzel, string> Tasten(
        Bausteineinstellungen einstellungen, Dictionary<string, Quelleneintrag> eintraege)
    {
        var tasten = new Dictionary<Kuerzel, string>();

        foreach (var (name, eintrag) in einstellungen.Tasten ?? [])
        {
            if (Kuerzel.Aus(name) is not { } kuerzel || eintrag is null)
            {
                warne($"Taste „{name}“ ohne Belegung, sie wird übergangen.");
                continue;
            }

            if (Kuerzelregeln.IstReserviert(kuerzel))
            {
                warne($"Taste „{kuerzel}“ gehört dem Feld, die Belegung wird übergangen.");
                continue;
            }

            if (tasten.ContainsKey(kuerzel))
            {
                warne($"Taste „{kuerzel}“ ist doppelt belegt, die erste Belegung gilt.");
                continue;
            }

            if (Ziel(kuerzel, eintrag, eintraege) is { } schluessel)
            {
                tasten[kuerzel] = schluessel;

                if (Kuerzelregeln.IstRiskant(kuerzel))
                {
                    warne($"Strg+{kuerzel} ist belegt: bei offenem Feld bekommt das Programm diese Taste nicht.");
                }
            }
        }

        return tasten;
    }

    private string? Ziel(Kuerzel kuerzel, Tasteneintrag eintrag, Dictionary<string, Quelleneintrag> eintraege)
    {
        if (!string.IsNullOrEmpty(eintrag.Text))
        {
            var text = Textpruefung.Normalisiert(eintrag.Text);
            var baustein = new Baustein(Baustein.Textschluessel(kuerzel), "Strg+" + kuerzel, "Tasten", Herkunft.Text);
            eintraege[baustein.Schluessel] = Quelleneintrag.Fest(baustein, text);
            return baustein.Schluessel;
        }

        if (string.IsNullOrEmpty(eintrag.Baustein))
        {
            warne($"Taste „{kuerzel}“ nennt weder „text“ noch „baustein“.");
            return null;
        }

        if (!eintraege.ContainsKey(eintrag.Baustein))
        {
            warne($"Taste „{kuerzel}“ nennt einen Baustein, den es nicht gibt.");
        }

        return eintrag.Baustein;
    }

    private Angaben Zusammen(Angaben vorgabe, Angabeneintrag eintrag) => vorgabe with
    {
        // Leeres unter den Stichwörtern (etwa „null“) zählt nicht.
        Stichworte = eintrag.Stichworte?.OfType<string>().Where(s => s.Length > 0).ToList() ?? vorgabe.Stichworte,
        Einfuegen = Wahl(eintrag.Einfuegen, vorgabe.Einfuegen, "einfuegen"),
        Sofort = eintrag.Sofort ?? vorgabe.Sofort,
        Platzhalter = eintrag.Platzhalter ?? vorgabe.Platzhalter,
        Danach = Wahl(eintrag.Danach, vorgabe.Danach, "danach"),
        Stopp = eintrag.Stopp is null ? vorgabe.Stopp : Wahl(eintrag.Stopp, Stoppart.Taste, "stopp"),
    };

    private T Wahl<T>(string? wert, T vorgabe, string name)
        where T : struct, Enum
    {
        if (wert is null)
        {
            return vorgabe;
        }

        foreach (var moeglich in Enum.GetValues<T>())
        {
            if (string.Equals(moeglich.ToString(), wert, StringComparison.OrdinalIgnoreCase))
            {
                return moeglich;
            }
        }

        warne($"{name}: unbekannter Wert, es gilt die Vorgabe.");
        return vorgabe;
    }
}
