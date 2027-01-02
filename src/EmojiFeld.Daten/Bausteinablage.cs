using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Daten;

/// <summary>
/// Legt im Datenordner an, belegt Tasten und hält die Angaben. Umbenennen liegt in <see cref="Eintragsschreiber"/>,
/// vorhandene Texte schreibt <see cref="Eintragstexte"/>; „bausteine.json“ ändern beide über diese Klasse. Die
/// Datei wird als Baum geändert (unbekannte Felder bleiben, Kommentare nicht: eine kommentierte Fassung wird als
/// „.kommentiert-&lt;Zeit&gt;“ aufgehoben), nur der Text einer Taste wird an seiner Stelle ersetzt. Eine Datei, die
/// der Leser des Feldes ablehnt, oder eine neuere bleibt, wie sie ist. Jede Änderung geschieht atomar, die
/// Vorgängerfassung bleibt als „.vorher“.
/// </summary>
public sealed class Bausteinablage(Bausteinverzeichnis verzeichnis, Action<string> warne) : IBausteinablage
{
    private const string EigeneSammlung = "Eigene";
    private const string EigeneAblaeufe = "Abläufe";

    private const string Kennwortnotiz = "# Keine Kennwörter hineinschreiben: alles ist Klartext.";

    // Was ein neuer Ablauf mitbringt: ein Schritt zum Ausprobieren und das Format zum Nachlesen.
    private const string Vorlagentext = $"""
        # Je Zeile ein Schritt, Zeilen mit # sind Notizen. Vor dem ersten Start zeigt das Feld alle Schritte.
        # text "Hallo"      tippt genau diesen Text
        # taste enter       drückt eine Taste: tab, strg+s, umschalt+tab, links 3
        # pause 500         wartet so viele Millisekunden
        # takt 40           Millisekunden zwischen den Zeichen
        # wiederhole 3      der ganze Ablauf, auch „wiederhole endlos“; nur vor dem ersten Schritt
        # stopp esc         nur Esc stoppt statt jeder Taste; nur vor dem ersten Schritt
        {Kennwortnotiz}
        text "Hallo"
        """;
    private static readonly UTF8Encoding Streng = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public string Ordner => verzeichnis.Ordner;

    private string Json => Path.Combine(Ordner, "bausteine.json");

    private string Wurzel => Path.Combine(Ordner, "bausteine");

    public Ergebnis<string> Belege(Kuerzel kuerzel, Tasteninhalt inhalt) => Aendere(wurzel =>
    {
        var tasten = Tasten(wurzel);
        Entferne(wurzel, kuerzel);
        tasten[kuerzel.ToString()] = inhalt.Baustein is { } baustein
            ? new JsonObject { ["baustein"] = baustein }
            : new JsonObject { ["text"] = inhalt.Text };
    });

    public Ergebnis<string> Loese(IReadOnlyList<Kuerzel> tasten) => Aendere(wurzel =>
    {
        Tasten(wurzel); // ohne Angabe „tasten“ erst die Tasten ab Werk hinschreiben

        foreach (var kuerzel in tasten)
        {
            Entferne(wurzel, kuerzel);
        }
    });

    public Ergebnis<string> Verlege(Kuerzel von, Kuerzel nach) => Aendere(wurzel =>
    {
        var tasten = Tasten(wurzel);

        if (von == nach || Fuer(tasten, von).LastOrDefault() is not { } name || tasten[name] is not { } eintrag)
        {
            return;
        }

        var angaben = Wert(wurzel, "angaben") is JsonObject alle && Fuer(alle, von).LastOrDefault() is { } alt
            ? alle[alt]?.DeepClone()
            : null;
        var kopie = eintrag.DeepClone();
        Entferne(wurzel, von);
        Entferne(wurzel, nach);
        tasten[nach.ToString()] = kopie;

        if (angaben is not null)
        {
            Objekt(wurzel, "angaben")[Baustein.Textschluessel(nach)] = angaben;
        }
    });

    public Ergebnis<string> Stelle(string schluessel, Angaben angaben) => Aendere(wurzel =>
    {
        var alle = Objekt(wurzel, "angaben");

        if (alle[schluessel] is not JsonObject eintrag)
        {
            alle[schluessel] = eintrag = [];
        }

        Setze(eintrag, "einfuegen", Schreibweise(angaben.Einfuegen));
        Setze(eintrag, "sofort", angaben.Sofort);
        Setze(eintrag, "danach", Schreibweise(angaben.Danach));

        if (angaben.Platzhalter is { } platzhalter)
        {
            Setze(eintrag, "platzhalter", platzhalter);
        }

        if (angaben.Stopp is { } stopp)
        {
            Setze(eintrag, "stopp", Schreibweise(stopp));
        }
    });

    public string Ablaufvorlage => Vorlagentext.ReplaceLineEndings("\n");

    // Als Liste braucht es das Format nicht: nur den Hinweis und den Schritt zum Ausprobieren.
    public string Listenvorlage => Kennwortnotiz + "\ntext \"Hallo\"";

    public Ergebnis<string> LegeAn(string name, Baustein? nahe, string text = "") =>
        Zieldatei(nahe, ablauf: false) is { } ziel ? Haenge(ziel, name, text) : KeineSammlung(EigeneSammlung);

    public Ergebnis<string> LegeAnAblauf(string name, Baustein? nahe, string? text = null) =>
        Zieldatei(nahe, ablauf: true) is { } ziel
            ? Haenge(ziel, name, text ?? Ablaufvorlage)
            : KeineSammlung(EigeneAblaeufe);

    /// <summary>
    /// In welche Datei ein neuer Eintrag kommt: in die Sammlung von <paramref name="nahe"/>, sonst in die eigene;
    /// nichts, wenn keine frei ist.
    /// </summary>
    internal string? Zieldatei(Baustein? nahe, bool ablauf)
    {
        // Angehängt wird nur an Sammlungen: eine Datei ohne Marke würde sonst zur bloßen Notiz.
        var herkunft = ablauf ? Herkunft.Ablauf : Herkunft.Datei;

        if (nahe?.Herkunft == herkunft && verzeichnis.Pfad(nahe) is { } datei && IstSammlung(datei))
        {
            return datei;
        }

        return ablauf ? Eigene(EigeneAblaeufe, Ordnerquelle.Ablaufendung) : EigeneDatei();
    }

    public Ergebnis<string> Datei(Baustein baustein)
    {
        switch (baustein.Herkunft)
        {
            case Herkunft.Vorlage:
                var text = verzeichnis.Lies(baustein);
                var kopie = text.Ok ? Kopiere(baustein, text.Wert) : Ergebnis<Kopie>.Schlecht(text.Fehler);
                return kopie.Ok ? Ergebnis<string>.Gut(kopie.Wert.Datei) : Ergebnis<string>.Schlecht(kopie.Fehler);
            case Herkunft.Text:
                return File.Exists(Json) ? Ergebnis<string>.Gut(Json) : Aendere(_ => { });
            default:
                return verzeichnis.Pfad(baustein) is { } pfad && File.Exists(pfad)
                    ? Ergebnis<string>.Gut(pfad)
                    : Ergebnis<string>.Schlecht("Die Datei dieses Bausteins gibt es nicht.");
        }
    }

    internal sealed record Kopie(string Datei, string Schluessel);

    // Eine Vorlage ändern heißt: eine eigene Fassung anlegen. Ihre Tasten ziehen mit.
    internal Ergebnis<Kopie> Kopiere(Baustein vorlage, string text)
    {
        // Erst prüfen, ob sich die Kopie auch eintragen lässt: sonst bliebe sie verwaist liegen.
        var pruefung = LiesZumAendern();

        if (!pruefung.Ok)
        {
            return Ergebnis<Kopie>.Schlecht(pruefung.Fehler);
        }

        var tasten = verzeichnis.Lies().Tasten.TastenFuer(vorlage.Schluessel).ToList();

        if (EigeneDatei() is not { } ziel)
        {
            return Ergebnis<Kopie>.Schlecht(KeineSammlung(EigeneSammlung).Fehler!);
        }

        var kopie = Haenge(ziel, vorlage.Name, text);

        if (!kopie.Ok)
        {
            return Ergebnis<Kopie>.Schlecht(kopie.Fehler);
        }

        var geschrieben = Stelle(kopie.Wert, vorlage.Angaben with { Platzhalter = true });

        foreach (var kuerzel in tasten)
        {
            geschrieben = geschrieben.Ok ? Belege(kuerzel, new Tasteninhalt(kopie.Wert, null)) : geschrieben;
        }

        return geschrieben.Ok
            ? Ergebnis<Kopie>.Gut(new Kopie(ziel, kopie.Wert))
            : Ergebnis<Kopie>.Schlecht(geschrieben.Fehler);
    }

    private string? EigeneDatei() => Eigene(EigeneSammlung, ".md");

    private string? Eigene(string name, string endung) => Enumerable.Range(1, 99)
        .Select(i => Path.Combine(Wurzel, i == 1 ? name + endung : $"{name} {i}{endung}"))
        .FirstOrDefault(pfad => !File.Exists(pfad) || IstSammlung(pfad));

    private static Ergebnis<string> KeineSammlung(string name) =>
        Ergebnis<string>.Schlecht($"Keine freie Sammlung „{name}“: bitte eine mit Marke versehen.");

    private static bool IstSammlung(string pfad) =>
        Textdatei.Lies(pfad) is { Ok: true } gelesen && (gelesen.Wert.Length == 0 || Sammlung.Lies(gelesen.Wert)[0].Name is not null);

    /// <returns>Der Schlüssel des neuen Bausteins.</returns>
    private Ergebnis<string> Haenge(string pfad, string name, string text)
    {
        try
        {
            var alt = File.Exists(pfad) ? Streng.GetString(File.ReadAllBytes(pfad)) : string.Empty;
            var umbruch = alt.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            var vergeben = Sammlung.Lies(Textpruefung.Normalisiert(alt)).Select(t => t.Name).ToHashSet();
            var frei = FreierName(name, vergeben);

            // Der Umbruch am bisherigen Ende wird zur trennenden Leerzeile: kein vorhandener Text ändert sich.
            var trenner = alt.Length == 0 ? string.Empty : alt.EndsWith('\n') ? umbruch : umbruch + umbruch;
            var block = "=== " + frei + "\n" + (text.Length == 0 ? string.Empty : Sammlung.Maskiert(text) + "\n");
            var neu = alt + trenner + block.Replace("\n", umbruch, StringComparison.Ordinal);

            // Gegenlesen vor dem Schreiben: alles wie vorher, dahinter genau dieser.
            if (!NurAngehaengt(alt, neu, new(frei, text)))
            {
                return Ergebnis<string>.Schlecht("So lässt sich der Text nicht anhängen: nichts gespeichert.");
            }

            PrivaterOrdner.LegeAn(Path.GetDirectoryName(Path.GetFullPath(pfad))!);
            SichereDatei.Schreibe(pfad, strom => strom.Write(Streng.GetBytes(neu)));
            verzeichnis.Vergiss();
            var relativ = Path.GetRelativePath(Wurzel, pfad).Replace(Path.DirectorySeparatorChar, '/');
            var art = relativ.EndsWith(Ordnerquelle.Ablaufendung, StringComparison.OrdinalIgnoreCase) ? "ablauf" : "datei";
            return Ergebnis<string>.Gut($"{art}:{relativ}#{frei}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            warne($"{pfad} lässt sich nicht ergänzen: {e.GetType().Name}");
            return Ergebnis<string>.Schlecht("Die Sammlung lässt sich nicht ergänzen.");
        }
    }

    private static bool NurAngehaengt(string vorher, string nachher, Sammlungsteil neu) => Sammlung
        .Lies(Textpruefung.Normalisiert(vorher))
        .Where(t => t.Name is not null)
        .Append(neu)
        .SequenceEqual(Sammlung.Lies(Textpruefung.Normalisiert(nachher)));

    // Eine Zeile, nicht leer, und in der Datei noch nicht vergeben.
    private static string FreierName(string name, HashSet<string?> vergeben)
    {
        var zeile = string.Join(' ', name.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
        zeile = zeile.Length == 0 ? "Neuer Baustein" : zeile;
        var frei = zeile;

        for (var i = 2; vergeben.Contains(frei); i++)
        {
            frei = $"{zeile} {i}";
        }

        return frei;
    }

    internal sealed record Zustand(byte[] Alt, JsonObject Baum);

    // Geändert wird nur, was der Leser des Feldes annimmt: gültiges JSON allein genügt nicht.
    internal Ergebnis<Zustand> LiesZumAendern()
    {
        try
        {
            if (Dateistand.IstToterLink(Json))
            {
                return Ergebnis<Zustand>.Schlecht("bausteine.json ist nicht lesbar: nichts gespeichert.");
            }

            var alt = File.Exists(Json) ? File.ReadAllBytes(Json) : Encoding.UTF8.GetBytes(BausteinDatei.Anfang);

            if (BausteinDatei.Gelesen(alt).Fassung > Bausteineinstellungen.AktuelleFassung)
            {
                return Ergebnis<Zustand>.Schlecht("bausteine.json ist von einer neueren Version: nichts gespeichert.");
            }

            return Ergebnis<Zustand>.Gut(new Zustand(alt, Baum(alt)));
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException)
        {
            return Ergebnis<Zustand>.Schlecht("bausteine.json ist beschädigt: nichts gespeichert.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"{Json} lässt sich nicht lesen: {e.GetType().Name}");
            return Ergebnis<Zustand>.Schlecht("bausteine.json ist nicht lesbar: nichts gespeichert.");
        }
    }

    internal Ergebnis<string> Aendere(Action<JsonObject> aendere)
    {
        var stand = LiesZumAendern();

        if (!stand.Ok)
        {
            return Ergebnis<string>.Schlecht(stand.Fehler);
        }

        try
        {
            aendere(stand.Wert.Baum);
            PrivaterOrdner.LegeAn(Ordner);

            if (File.Exists(Json) && HatKommentare(stand.Wert.Alt))
            {
                BausteinDatei.BewahreKopie(Json, stand.Wert.Alt, "kommentiert", warne);
            }

            SichereDatei.Schreibe(Json, strom => Schreibe(stand.Wert.Baum, strom));
            verzeichnis.Vergiss();
            return Ergebnis<string>.Gut(Json);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException)
        {
            return Ergebnis<string>.Schlecht("bausteine.json ist beschädigt: nichts gespeichert.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"{Json} lässt sich nicht speichern: {e.GetType().Name}");
            return Ergebnis<string>.Schlecht("bausteine.json lässt sich nicht speichern.");
        }
    }

    /// <summary>Schreibt fertigen Inhalt nach „bausteine.json“, der Vorgänger bleibt als „.vorher“.</summary>
    internal bool SchreibeJson(byte[] inhalt)
    {
        try
        {
            PrivaterOrdner.LegeAn(Ordner);
            SichereDatei.Schreibe(Json, strom => strom.Write(inhalt));
            verzeichnis.Vergiss();
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"{Json} lässt sich nicht speichern: {e.GetType().Name}");
            return false;
        }
    }

    private static void Schreibe(JsonObject baum, Stream strom)
    {
        using (var schreiber = new Utf8JsonWriter(strom, new JsonWriterOptions
        {
            Indented = true,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // „←“ bleibt lesbar
        }))
        {
            baum.WriteTo(schreiber);
        }

        strom.WriteByte((byte)'\n');
    }

    private static JsonObject Baum(byte[] inhalt)
    {
        var optionen = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        return JsonNode.Parse(BausteinDatei.OhneKennung(inhalt), documentOptions: optionen) as JsonObject
            ?? throw new JsonException("kein Objekt");
    }

    private static bool HatKommentare(byte[] inhalt)
    {
        var leser = new Utf8JsonReader(BausteinDatei.OhneKennung(inhalt), new JsonReaderOptions
        {
            CommentHandling = JsonCommentHandling.Allow,
            AllowTrailingCommas = true,
        });

        while (leser.Read())
        {
            if (leser.TokenType == JsonTokenType.Comment)
            {
                return true;
            }
        }

        return false;
    }

    // Ohne Angabe „tasten“ gelten die Tasten ab Werk: sie werden mitgeschrieben, sonst gingen sie verloren.
    private static JsonObject Tasten(JsonObject wurzel) => Wert(wurzel, "tasten") as JsonObject
        ?? Fuege(wurzel, "tasten", (JsonObject)Baum(Encoding.UTF8.GetBytes(BausteinDatei.Anfang))["tasten"]!.DeepClone());

    private static JsonObject Objekt(JsonObject wurzel, string name) =>
        Wert(wurzel, name) as JsonObject ?? Fuege(wurzel, name, []);

    // Gelesen wird ohne Rücksicht auf Groß und Klein, also auch hier.
    internal static List<string> Namen(JsonObject objekt, string name) =>
        objekt.Select(p => p.Key).Where(k => k.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();

    internal static JsonNode? Wert(JsonObject objekt, string name) =>
        Namen(objekt, name) is [.., var letzter] ? objekt[letzter] : null;

    private static void Setze(JsonObject objekt, string name, JsonNode wert)
    {
        foreach (var vorhanden in Namen(objekt, name))
        {
            objekt.Remove(vorhanden);
        }

        objekt[name] = wert;
    }

    private static JsonObject Fuege(JsonObject objekt, string name, JsonObject wert)
    {
        Setze(objekt, name, wert);
        return wert;
    }

    // Die Namen unter „tasten“ bzw. „angaben“, die diese Taste meinen.
    private static List<string> Fuer(JsonObject objekt, Kuerzel kuerzel) => objekt
        .Select(p => p.Key)
        .Where(k => Kuerzel.Aus(k.StartsWith(Baustein.TextPraefix, StringComparison.OrdinalIgnoreCase)
            ? k[Baustein.TextPraefix.Length..]
            : k) == kuerzel)
        .ToList();

    // Mit der Belegung gehen auch die Angaben ihrer Texttaste: der nächste Text dort erbt nichts.
    private static void Entferne(JsonObject wurzel, Kuerzel kuerzel)
    {
        if (Wert(wurzel, "tasten") is JsonObject tasten)
        {
            foreach (var name in Fuer(tasten, kuerzel))
            {
                tasten.Remove(name);
            }
        }

        if (Wert(wurzel, "angaben") is JsonObject angaben)
        {
            foreach (var name in Fuer(angaben, kuerzel)
                .Where(n => n.StartsWith(Baustein.TextPraefix, StringComparison.OrdinalIgnoreCase)))
            {
                angaben.Remove(name);
            }
        }
    }

    private static string Schreibweise<T>(T wert)
        where T : struct, Enum
    {
        var name = wert.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }
}
