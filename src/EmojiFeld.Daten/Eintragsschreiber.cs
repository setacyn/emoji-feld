using System.Text;
using System.Text.Json.Nodes;
using EmojiFeld.Anwendung;
using EmojiFeld.Kern;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Daten;

/// <summary>
/// Gibt Einträgen im Datenordner neue Namen. Geschrieben wird erst, wenn feststeht, dass „bausteine.json“ lesbar
/// und nicht neuer ist. In einer Sammlung ändert sich allein die Markenzeile; eine verlinkte Datei nie.
/// </summary>
public sealed class Eintragsschreiber(Bausteinablage ablage, Bausteinverzeichnis verzeichnis, Action<string> warne)
    : IEintragsschreiber
{
    private const string Verweisschluessel = "verweis:";
    private const int HoechstensNameByte = 255; // mehr trägt ein Dateisystem hier nicht
    private const int HoechstensNameZeichen = 255; // mehr lässt sich im Feld nicht ändern
    private const string Weg = "Diesen Eintrag gibt es nicht mehr.";
    private const string Fest = "Diesen Eintrag kann man nicht umbenennen.";
    private static readonly UTF8Encoding Streng = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    // Ein Eintrag aus einer Datei: ihr Pfad, sein Schlüssel ohne Marke und seine Marke, falls er eine hat.
    private sealed record Fundstelle(string Pfad, string Stamm, string? Marke);

    private string Wurzel => Path.Combine(verzeichnis.Ordner, "bausteine");

    public string? Sammlung(Baustein? nahe, bool ablauf)
    {
        if (ablage.Zieldatei(nahe, ablauf) is not { } pfad)
        {
            return null;
        }

        var relativ = Relativ(pfad);
        return relativ[..^Path.GetExtension(relativ).Length];
    }

    public Ergebnis<string> Name(Baustein eintrag)
    {
        string? name;

        if (eintrag.Herkunft == Herkunft.Verweis)
        {
            var einstellungen = Einstellungen();

            if (!einstellungen.Ok)
            {
                return Ergebnis<string>.Schlecht(einstellungen.Fehler);
            }

            name = Verweis(einstellungen.Wert, eintrag) is { } verweis
                ? verweis.Name ?? Path.GetFileNameWithoutExtension(verweis.Datei)
                : null;
        }
        else if (!Menue.Umbenennbar(eintrag))
        {
            return Ergebnis<string>.Schlecht(Fest);
        }
        else
        {
            name = Finde(eintrag) is { } stelle ? stelle.Marke ?? Path.GetFileNameWithoutExtension(stelle.Pfad) : null;
        }

        return name switch
        {
            null => Ergebnis<string>.Schlecht(Weg),
            { Length: > HoechstensNameZeichen } => Ergebnis<string>.Schlecht("Der Name ist zu lang, um ihn im Feld zu ändern."),
            _ => Ergebnis<string>.Gut(name),
        };
    }

    public Ergebnis<Umbenannt> Benenne(Baustein eintrag, string name)
    {
        var neu = name.Trim();

        if (neu.Length == 0)
        {
            return Schlecht("Der Name darf nicht leer sein.");
        }

        // Vor jedem Schreiben: lässt sich „bausteine.json“ nicht nachziehen, bleibt alles, wie es ist.
        var einstellungen = Einstellungen();

        if (!einstellungen.Ok)
        {
            return Schlecht(einstellungen.Fehler);
        }

        if (!Menue.Umbenennbar(eintrag))
        {
            return Schlecht(Fest);
        }

        if (eintrag.Herkunft == Herkunft.Verweis)
        {
            return BenenneVerweis(einstellungen.Wert, eintrag, neu);
        }

        return Finde(eintrag) switch
        {
            null => Schlecht(Weg),
            { Marke: null } stelle => BenenneDatei(einstellungen.Wert, eintrag, stelle, neu),
            var stelle => BenenneMarke(einstellungen.Wert, eintrag, stelle, stelle.Marke, neu),
        };
    }

    private Ergebnis<Bausteineinstellungen> Einstellungen()
    {
        var stand = ablage.LiesZumAendern();
        return stand.Ok
            ? Ergebnis<Bausteineinstellungen>.Gut(BausteinDatei.Gelesen(stand.Wert.Alt))
            : Ergebnis<Bausteineinstellungen>.Schlecht(stand.Fehler);
    }

    private Fundstelle? Finde(Baustein eintrag)
    {
        verzeichnis.Lies();

        if (verzeichnis.Pfad(eintrag) is not { } pfad)
        {
            return null;
        }

        var stamm = (eintrag.Herkunft == Herkunft.Ablauf ? "ablauf:" : "datei:") + Relativ(pfad);

        if (eintrag.Schluessel == stamm)
        {
            return new(pfad, stamm, null);
        }

        return eintrag.Schluessel.StartsWith(stamm + "#", StringComparison.Ordinal)
            ? new(pfad, stamm, eintrag.Schluessel[(stamm.Length + 1)..])
            : null;
    }

    private string Relativ(string pfad) =>
        Path.GetRelativePath(Wurzel, pfad).Replace(Path.DirectorySeparatorChar, '/');

    // In derselben Gruppe steht kein zweiter Eintrag gleichen Namens.
    private bool Vergeben(Baustein eintrag, string name) => verzeichnis.Lies().Bausteine.Values.Any(b =>
        b.Schluessel != eintrag.Schluessel && Menue.Umbenennbar(b) && b.Kategorie == eintrag.Kategorie && b.Name == name);

    private static Ergebnis<Umbenannt> Belegt(string name) =>
        Schlecht($"Den Namen „{name}“ gibt es in dieser Sammlung schon.");

    private static Ergebnis<Umbenannt> Schlecht(string fehler) => Ergebnis<Umbenannt>.Schlecht(fehler);

    private Ergebnis<Umbenannt> BenenneMarke(
        Bausteineinstellungen einstellungen, Baustein eintrag, Fundstelle stelle, string marke, string neu)
    {
        var gelesen = Textdatei.Lies(stelle.Pfad);

        if (!gelesen.Ok)
        {
            return Schlecht(gelesen.Fehler);
        }

        var teile = Kern.Bausteine.Sammlung.Lies(gelesen.Wert);
        var index = teile.Select(t => t.Name).ToList().IndexOf(marke);

        if (index < 0)
        {
            return Schlecht(Weg);
        }

        if (teile.Where((t, i) => i != index).Any(t => t.Name == neu) || Vergeben(eintrag, neu))
        {
            return Belegt(neu);
        }

        try
        {
            var roh = Streng.GetString(File.ReadAllBytes(stelle.Pfad));
            var geaendert = Kern.Bausteine.Sammlung.Benenne(roh, marke, neu);

            // Gegenlesen vor dem Schreiben: dieselben Teile, nur dieser Name anders.
            if (geaendert is null || !NurDerName(roh, geaendert, index, neu))
            {
                return Schlecht("In dieser Datei lässt sich nicht nur der Name ändern: nichts gespeichert.");
            }

            SichereDatei.Schreibe(stelle.Pfad, strom => strom.Write(Streng.GetBytes(geaendert)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            warne($"{stelle.Pfad} lässt sich nicht ändern: {e.GetType().Name}");
            return Schlecht("Die Sammlung lässt sich nicht ändern.");
        }

        verzeichnis.Vergiss();
        return ZieheNach(einstellungen, eintrag.Schluessel, $"{stelle.Stamm}#{neu}");
    }

    private static bool NurDerName(string vorher, string nachher, int index, string neu)
    {
        var alt = Kern.Bausteine.Sammlung.Lies(Textpruefung.Normalisiert(vorher)).ToList();
        var geaendert = Kern.Bausteine.Sammlung.Lies(Textpruefung.Normalisiert(nachher));

        if (index >= alt.Count)
        {
            return false;
        }

        alt[index] = alt[index] with { Name = neu };
        return alt.SequenceEqual(geaendert);
    }

    // Ohne Marke ist der Dateiname der Name: die Datei heißt um, die Endung bleibt.
    private Ergebnis<Umbenannt> BenenneDatei(
        Bausteineinstellungen einstellungen, Baustein eintrag, Fundstelle stelle, string neu)
    {
        if (neu.Contains('/'))
        {
            return Schlecht("Ein Dateiname kann keinen „/“ enthalten.");
        }

        // Versteckte Dateien liest das Feld nicht: der Eintrag verschwände.
        if (neu.StartsWith('.'))
        {
            return Schlecht("Der Name kann nicht mit einem Punkt beginnen.");
        }

        var dateiname = neu + Path.GetExtension(stelle.Pfad);

        if (Encoding.UTF8.GetByteCount(dateiname) > HoechstensNameByte)
        {
            return Schlecht("Der Name ist für das Dateisystem zu lang.");
        }

        var ziel = Path.Combine(Path.GetDirectoryName(stelle.Pfad) ?? Wurzel, dateiname);

        if (Path.Exists(ziel) || new FileInfo(ziel).LinkTarget is not null)
        {
            return Schlecht($"Die Datei „{dateiname}“ gibt es schon.");
        }

        if (Vergeben(eintrag, neu))
        {
            return Belegt(neu);
        }

        try
        {
            if (Verlinkt(einstellungen, stelle.Pfad))
            {
                return Schlecht("Ein Verweis in bausteine.json zeigt auf diese Datei: erst den Verweis ändern.");
            }

            File.Move(stelle.Pfad, ziel);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"{stelle.Pfad} lässt sich nicht umbenennen: {e.GetType().Name}");
            return Schlecht("Die Datei lässt sich nicht umbenennen.");
        }

        verzeichnis.Vergiss();
        return ZieheNach(einstellungen, eintrag.Schluessel, stelle.Stamm[..^Path.GetFileName(stelle.Pfad).Length] + dateiname);
    }

    // Ein Verweis bräche, wenn sein Weg zum Inhalt über diese Datei führt: direkt oder über Verknüpfungen.
    private bool Verlinkt(Bausteineinstellungen einstellungen, string datei)
    {
        var gesucht = MitEchtemOrdner(datei);
        return (einstellungen.Verweise ?? []).Any(v =>
            v?.Datei is { Length: > 0 } angabe && verzeichnis.Zielpfad(angabe) is { } ziel && FuehrtUeber(ziel, gesucht));
    }

    private static bool FuehrtUeber(string anfang, string gesucht)
    {
        var stelle = MitEchtemOrdner(anfang);

        for (var schritte = 0; schritte < 40; schritte++)
        {
            if (stelle == gesucht)
            {
                return true;
            }

            if (new FileInfo(stelle).LinkTarget is not { } ziel)
            {
                return false;
            }

            stelle = MitEchtemOrdner(Path.GetFullPath(ziel, Path.GetDirectoryName(stelle) ?? "/"));
        }

        return false;
    }

    // Verknüpfte Ordner aufgelöst; die Datei selbst bleibt, wie sie heißt.
    private static string MitEchtemOrdner(string pfad)
    {
        var teile = pfad.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var ordner = "/";

        foreach (var teil in teile.SkipLast(1))
        {
            ordner = Path.Combine(ordner, teil);
            var eintrag = new DirectoryInfo(ordner);

            if (eintrag.LinkTarget is not null && eintrag.ResolveLinkTarget(returnFinalTarget: true) is { } ziel)
            {
                ordner = ziel.FullName;
            }
        }

        return teile.Length == 0 ? ordner : Path.Combine(ordner, teile[^1]);
    }

    private static Verweiseintrag? Verweis(Bausteineinstellungen einstellungen, Baustein eintrag) =>
        einstellungen.Verweise?.FirstOrDefault(v =>
            v is { Datei.Length: > 0 } && Verweisschluessel + v.Id == eintrag.Schluessel);

    // Nur „verweise[].name“: die verlinkte Datei bleibt, der Schlüssel auch.
    private Ergebnis<Umbenannt> BenenneVerweis(Bausteineinstellungen einstellungen, Baustein eintrag, string neu)
    {
        if (Verweis(einstellungen, eintrag)?.Id is not { } id)
        {
            return Schlecht(Weg);
        }

        if (Vergeben(eintrag, neu))
        {
            return Belegt(neu);
        }

        var geschrieben = ablage.Aendere(wurzel =>
        {
            var verweis = (Bausteinablage.Wert(wurzel, "verweise") as JsonArray)?.OfType<JsonObject>()
                .FirstOrDefault(v => Text(v, "id") == id);

            if (verweis is not null)
            {
                verweis[Bausteinablage.Namen(verweis, "name") is [var vorhanden] ? vorhanden : "name"] = neu;
            }
        });

        return geschrieben.Ok
            ? Ergebnis<Umbenannt>.Gut(new Umbenannt(eintrag.Schluessel))
            : Schlecht(geschrieben.Fehler);
    }

    // Tasten und Angaben zeigen auf den neuen Schlüssel. Geschrieben wird nur, wenn der alte dort vorkommt.
    private Ergebnis<Umbenannt> ZieheNach(Bausteineinstellungen vorher, string alt, string neu)
    {
        var genannt = (vorher.Tasten?.Values.Any(t => t?.Baustein == alt) ?? false)
            || (vorher.Angaben?.ContainsKey(alt) ?? false);

        if (!genannt)
        {
            return Ergebnis<Umbenannt>.Gut(new Umbenannt(neu));
        }

        var geschrieben = ablage.Aendere(wurzel =>
        {
            foreach (var taste in (Bausteinablage.Wert(wurzel, "tasten") as JsonObject)?.Select(p => p.Value)
                .OfType<JsonObject>() ?? [])
            {
                if (Text(taste, "baustein") == alt)
                {
                    taste[Bausteinablage.Namen(taste, "baustein")[^1]] = neu;
                }
            }

            if (Bausteinablage.Wert(wurzel, "angaben") is JsonObject angaben && angaben[alt] is { } daten)
            {
                angaben.Remove(alt);
                angaben[neu] = daten;
            }
        });

        return Ergebnis<Umbenannt>.Gut(new Umbenannt(
            neu, geschrieben.Ok ? null : "In bausteine.json zeigen Taste und Angaben noch auf den alten Namen."));
    }

    private static string? Text(JsonObject objekt, string name) =>
        Bausteinablage.Wert(objekt, name) is JsonValue wert && wert.TryGetValue<string>(out var text) ? text : null;
}
