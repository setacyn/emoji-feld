using System.Security.Cryptography;
using System.Text;
using EmojiFeld.Anwendung;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Daten;

/// <summary>
/// Liest die Texte vorhandener Einträge zum Bearbeiten und schreibt sie zurück. Geschrieben wird erst, wenn die
/// Datei noch die vom Öffnen ist und das Gegenlesen des Neuen genau das Beabsichtigte ergibt; allein der Text (und
/// gegebenenfalls der Name) des Eintrags ändert sich. Die Datei eines Verweises wird nie geschrieben.
/// </summary>
public sealed class Eintragstexte(
    Bausteinablage ablage, Bausteinverzeichnis verzeichnis, Eintragsschreiber namen, Action<string> warne)
    : IEintragstexte
{
    private const string Geaendert = "Die Datei wurde außen geändert: nichts gespeichert.";
    private const string Weg = "Diesen Eintrag gibt es nicht mehr.";
    private const string Abweichend = "So lässt sich der Text nicht speichern, ohne anderes zu ändern: nichts gespeichert.";
    private static readonly UTF8Encoding Streng = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public Oeffnung Oeffne(Baustein eintrag) => eintrag.Herkunft switch
    {
        Herkunft.Verweis => new Oeffnung.NurAussen(Aussengrund.Verweis),
        Herkunft.Vorlage => OeffneVorlage(eintrag),
        Herkunft.Text => OeffneTaste(eintrag),
        _ => OeffneDatei(eintrag),
    };

    public Speicherung Speichere(Baustein eintrag, string? name, string text, string stand) => eintrag.Herkunft switch
    {
        Herkunft.Vorlage => SpeichereVorlage(eintrag, text, stand),
        Herkunft.Text => SpeichereTaste(eintrag, text, stand),
        Herkunft.Datei or Herkunft.Ablauf => SpeichereDatei(eintrag, name?.Trim(), text, stand),
        _ => new Speicherung.Gescheitert("Diesen Eintrag ändert das Feld nicht."),
    };

    private static string Pruefwert(byte[] inhalt) => Convert.ToHexString(SHA256.HashData(inhalt));

    private static Oeffnung Gelesen(string name, string text, byte[] stand) =>
        Textpruefung.FuerDenEditor(text) is { } grund
            ? new Oeffnung.NurAussen(grund)
            : new Oeffnung.Gelesen(name, text, Pruefwert(stand));

    private Oeffnung OeffneVorlage(Baustein vorlage)
    {
        var text = verzeichnis.Lies(vorlage);
        return text.Ok
            ? Gelesen(vorlage.Name, text.Wert, Encoding.UTF8.GetBytes(text.Wert))
            : new Oeffnung.Gescheitert(text.Fehler);
    }

    private Speicherung SpeichereVorlage(Baustein vorlage, string text, string stand)
    {
        var jetzt = verzeichnis.Lies(vorlage);

        if (!jetzt.Ok || Pruefwert(Encoding.UTF8.GetBytes(jetzt.Wert)) != stand)
        {
            return new Speicherung.Konflikt("Die Vorlage ist inzwischen eine andere: nichts gespeichert.");
        }

        var kopie = ablage.Kopiere(vorlage, text);
        return kopie.Ok
            ? new Speicherung.Gespeichert(kopie.Wert.Schluessel)
            : new Speicherung.Gescheitert(kopie.Fehler);
    }

    // Der Text steht in „bausteine.json“ selbst: Name und Taste bleiben.
    private Oeffnung OeffneTaste(Baustein eintrag)
    {
        var json = ablage.LiesZumAendern();

        if (!json.Ok)
        {
            return new Oeffnung.Gescheitert(json.Fehler);
        }

        // Der Prüfwert gilt nur dem Text dieser Taste: was sonst in der Datei geändert wird, steht nicht im Weg.
        return TexteDerTasten(json.Wert.Alt).GetValueOrDefault(Taste(eintrag)) is { } text
            ? Gelesen(eintrag.Name, Textpruefung.Normalisiert(text), Encoding.UTF8.GetBytes(text))
            : new Oeffnung.Gescheitert(Weg);
    }

    private Speicherung SpeichereTaste(Baustein eintrag, string text, string stand)
    {
        var json = ablage.LiesZumAendern();

        if (!json.Ok)
        {
            return new Speicherung.Gescheitert(json.Fehler);
        }

        var kuerzel = Taste(eintrag);

        if (TexteDerTasten(json.Wert.Alt).GetValueOrDefault(kuerzel) is not { } jetzt
            || Pruefwert(Encoding.UTF8.GetBytes(jetzt)) != stand)
        {
            return new Speicherung.Konflikt(Geaendert);
        }

        if (text.Length == 0)
        {
            return new Speicherung.Gescheitert("Eine Texttaste braucht Text; zum Lösen gibt es das Zahnrad.");
        }

        var neu = Tastentext.Ersetze(json.Wert.Alt, kuerzel, text);

        if (neu is null || !NurDieseTaste(json.Wert.Alt, neu, kuerzel, text))
        {
            return new Speicherung.Gescheitert(Abweichend);
        }

        return ablage.SchreibeJson(neu)
            ? new Speicherung.Gespeichert(eintrag.Schluessel)
            : new Speicherung.Gescheitert("bausteine.json lässt sich nicht speichern.");
    }

    private static Kuerzel Taste(Baustein eintrag) => Kuerzel.Aus(eintrag.Schluessel[Baustein.TextPraefix.Length..])!.Value;

    // Die Texte der Tasten, je Taste der erste: so gelten sie auch beim Einsetzen.
    private static Dictionary<Kuerzel, string> TexteDerTasten(byte[] json)
    {
        var tasten = BausteinDatei.Gelesen(json).Tasten
            ?? BausteinDatei.Gelesen(Encoding.UTF8.GetBytes(BausteinDatei.Anfang)).Tasten!;
        var texte = new Dictionary<Kuerzel, string>();

        foreach (var (name, eintrag) in tasten)
        {
            if (Kuerzel.Aus(name) is { } kuerzel && eintrag?.Text is { } text)
            {
                texte.TryAdd(kuerzel, text);
            }
        }

        return texte;
    }

    private static bool NurDieseTaste(byte[] alt, byte[] neu, Kuerzel kuerzel, string text)
    {
        var vorher = TexteDerTasten(alt);
        var nachher = TexteDerTasten(neu);
        return vorher.Count == nachher.Count && nachher.All(t => t.Key == kuerzel
            ? Textpruefung.Normalisiert(t.Value) == text
            : vorher.GetValueOrDefault(t.Key) == t.Value);
    }

    private Oeffnung OeffneDatei(Baustein eintrag)
    {
        if (namen.Finde(eintrag) is not { } stelle)
        {
            return new Oeffnung.Gescheitert("Die Datei dieses Bausteins gibt es nicht.");
        }

        var bytes = Textdatei.Bytes(stelle.Pfad);

        if (!bytes.Ok)
        {
            return bytes.Fehler == Textdatei.ZuGross
                ? new Oeffnung.NurAussen(Aussengrund.ZuGross)
                : new Oeffnung.Gescheitert(bytes.Fehler);
        }

        if (Entschluesselt(bytes.Wert) is not { } roh)
        {
            return new Oeffnung.NurAussen(Aussengrund.KeinUtf8);
        }

        var teile = Sammlung.Lies(Textpruefung.Normalisiert(roh));

        if (Index(teile, stelle.Marke) is not { } index)
        {
            return new Oeffnung.Gescheitert(Weg);
        }

        var name = stelle.Marke ?? Path.GetFileNameWithoutExtension(stelle.Pfad);
        return Gelesen(name, teile[index].Text, bytes.Wert);
    }

    private static string? Entschluesselt(byte[] bytes)
    {
        try
        {
            return Streng.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    private static int? Index(IReadOnlyList<Sammlungsteil> teile, string? marke)
    {
        for (var i = 0; i < teile.Count; i++)
        {
            if (teile[i].Name == marke)
            {
                return i;
            }
        }

        return null;
    }

    private Speicherung SpeichereDatei(Baustein eintrag, string? name, string text, string stand)
    {
        if (namen.Finde(eintrag) is not { } stelle)
        {
            return new Speicherung.Konflikt(Weg);
        }

        var bytes = Textdatei.Bytes(stelle.Pfad);

        if (!bytes.Ok || Pruefwert(bytes.Wert) != stand)
        {
            return new Speicherung.Konflikt(Geaendert);
        }

        var roh = Entschluesselt(bytes.Wert)!; // derselbe Stand wie beim Öffnen, dort ließ er sich lesen
        var teile = Sammlung.Lies(Textpruefung.Normalisiert(roh));

        if (Index(teile, stelle.Marke) is not { } index)
        {
            return new Speicherung.Konflikt(Weg);
        }

        if (stelle.Marke is null && Sammlung.EnthaeltMarke(text))
        {
            return new Speicherung.Gescheitert(
                "Ohne Marke darf keine Zeile mit „=== “ beginnen: die Datei würde zur Sammlung.");
        }

        var plan = Umbenennung(eintrag, stelle, teile, index, name);

        if (plan.Fehler is not null)
        {
            return new Speicherung.Gescheitert(plan.Fehler);
        }

        // Ein unveränderter Text bleibt, wie er in der Datei steht: Zeilenenden und „=== “ werden nicht angeglichen.
        var geschrieben = text == teile[index].Text ? roh : Sammlung.Ersetze(roh, index, text);

        if (geschrieben is not null && stelle.Marke is { } marke && name is not null)
        {
            geschrieben = Sammlung.Benenne(geschrieben, marke, name);
        }

        // Gegenlesen vor dem Schreiben: dieselben Teile, nur dieser anders.
        var soll = teile.ToList();
        soll[index] = new(stelle.Marke is null ? null : name ?? stelle.Marke, text);

        if (geschrieben is null || !soll.SequenceEqual(Sammlung.Lies(Textpruefung.Normalisiert(geschrieben))))
        {
            return new Speicherung.Gescheitert(Abweichend);
        }

        if (!Schreibe(stelle.Pfad, bytes.Wert, Streng.GetBytes(geschrieben), plan.Ziel))
        {
            return new Speicherung.Gescheitert("Die Datei lässt sich nicht ändern.");
        }

        return ZieheNach(plan.Einstellungen, eintrag.Schluessel, stelle, name, plan.Ziel);
    }

    // Was ein neuer Name verlangt, geprüft vor dem ersten Schreiben. Ohne neuen Namen: nichts.
    private (string? Fehler, Bausteineinstellungen? Einstellungen, string? Ziel) Umbenennung(
        Baustein eintrag, Eintragsschreiber.Fundstelle stelle, IReadOnlyList<Sammlungsteil> teile, int index, string? name)
    {
        if (name is null)
        {
            return default;
        }

        if (name.Length == 0)
        {
            return ("Der Name darf nicht leer sein.", null, null);
        }

        // Lässt sich „bausteine.json“ nicht nachziehen, bleibt alles, wie es ist.
        var einstellungen = namen.Einstellungen();

        if (!einstellungen.Ok)
        {
            return (einstellungen.Fehler, null, null);
        }

        if (stelle.Marke is null)
        {
            var ziel = namen.Zielname(einstellungen.Wert, eintrag, stelle, name);
            return ziel.Ok ? (null, einstellungen.Wert, ziel.Wert) : (ziel.Fehler, null, null);
        }

        var vergeben = teile.Where((t, i) => i != index).Any(t => t.Name == name) || namen.Vergeben(eintrag, name);
        return vergeben ? (Eintragsschreiber.SchonDa(name), null, null) : (null, einstellungen.Wert, null);
    }

    // Beides oder nichts: lässt sich die Datei danach nicht umbenennen, steht wieder der alte Inhalt da.
    private bool Schreibe(string pfad, byte[] alt, byte[] neu, string? ziel)
    {
        try
        {
            var anders = !neu.AsSpan().SequenceEqual(alt);

            if (anders)
            {
                SichereDatei.Schreibe(pfad, strom => strom.Write(neu));
            }

            if (ziel is not null)
            {
                try
                {
                    File.Move(pfad, ziel);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    if (anders)
                    {
                        SichereDatei.Schreibe(pfad, strom => strom.Write(alt));
                    }

                    throw;
                }
            }

            verzeichnis.Vergiss();
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warne($"{pfad} lässt sich nicht ändern: {e.GetType().Name}");
            verzeichnis.Vergiss();
            return false;
        }
    }

    private Speicherung ZieheNach(
        Bausteineinstellungen? einstellungen, string alt, Eintragsschreiber.Fundstelle stelle, string? name, string? ziel)
    {
        if (einstellungen is null)
        {
            return new Speicherung.Gespeichert(alt);
        }

        var schluessel = ziel is null ? $"{stelle.Stamm}#{name}" : Eintragsschreiber.Dateischluessel(stelle, ziel);
        var gezogen = namen.ZieheNach(einstellungen, alt, schluessel);
        return gezogen.Ok
            ? new Speicherung.Gespeichert(gezogen.Wert.Schluessel, gezogen.Wert.Warnung)
            : new Speicherung.Gescheitert(gezogen.Fehler);
    }
}
