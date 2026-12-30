Die mitgelieferten Vorlagen, im Format der Sammlungen. Je Marke: Kennung | Name | Gruppe.
Leerzeichen am Zeilenende gehören zum Text (Aufgabenkästchen, Zitat).

=== anfuehrung | Anführungszeichen | Zeichen
„{cursor}“

=== gedankenstrich | Gedankenstrich | Zeichen
–

=== auslassung | Auslassungspunkte | Zeichen
…

=== mal | Malzeichen | Zeichen
×

=== etwa | Ungefähr | Zeichen
≈

=== haken | Haken | Zeichen
✓

=== kreuz | Kreuz | Zeichen
✗

=== punkt | Aufzählungspunkt | Zeichen
•

=== datum | Datum | Datum und Zeit
{datum}

=== datum-iso | Datum (ISO) | Datum und Zeit
{datum-iso}

=== uhrzeit | Uhrzeit | Datum und Zeit
{uhrzeit}

=== datum-zeit | Datum und Uhrzeit | Datum und Zeit
{datum} {uhrzeit}

=== viele-gruesse | Viele Grüße | Grüße
Viele Grüße

=== mit-freundlichen-gruessen | Mit freundlichen Grüßen | Grüße
Mit freundlichen Grüßen

=== danke | Danke dir | Grüße
Danke dir!

=== codeblock | Codeblock | Markdown
```
{cursor}
```

=== kaestchen | Aufgabenkästchen | Markdown
- [ ] 

=== zitat | Zitat | Markdown
> 

=== hallo-welt | Hello World (C#) | Code
using System;

internal static class Program
{
    private static void Main()
    {
        Console.WriteLine("Hello, World!");{cursor}
    }
}

=== try-catch | try/catch (C#) | Code
try
{
    {cursor}
}
catch (Exception ex)
{
    logger.LogError(ex, "Operation failed");
    throw;
}

=== try-catch-async | async try/catch (TypeScript) | Code
try {
  await {cursor};
} catch (error) {
  console.error('Operation failed', error);
  throw error;
}

=== xunit-test | xUnit-Test (Arrange/Act/Assert) | Code
[Fact]
public void Should_{cursor}()
{
    // Arrange

    // Act

    // Assert
}

=== bash-kopf | Bash-Kopf | Code
#!/usr/bin/env bash
set -euo pipefail

{cursor}

=== prompt-erst-konzept | Erst Konzept | Prompts
Bitte zuerst ein Konzept: mindestens drei tragfähige Wege, bewertet, mit deiner Empfehlung. Gebaut wird erst nach meinem Wort.
Maßstab: hexagonal, SOLID, Clean Code.

=== prompt-zweiter-blick | Zweiter Blick | Prompts
Bevor du abschließt, sieh einmal ohne Auftrag hin: Was ist dir begegnet, das niemand wollte (ein Widerspruch, eine fragile
Stelle, eine Annahme, die nicht trägt)? Nenne es und sag, was du damit tust.

=== prompt-review-auftrag | Review-Auftrag | Prompts
Bitte prüfe den Stand auf Korrektheit, Architektur (hexagonal, SOLID, Clean Code), Sicherheit und Testgüte. Je Befund:
Schwere, Fundstelle, Begründung, Vorschlag. Nichts ändern.

=== prompt-stand-fortschreiben | Stand fortschreiben | Prompts
Bitte schreib den Stand fort: was fertig ist (mit Beleg), was offen ist, nächster Schritt. Auch Abgebrochenes.

=== prompt-weiter | Weiter, wo wir waren | Prompts
Lies zuerst den letzten Stand (PROGRESS oder Übergabe) und mach beim nächsten offenen Schritt weiter.

=== prompt-am-stueck | Am Stück | Prompts
Arbeite die Aufgabe am Stück zu Ende, nicht an Zwischenwerten anhalten. Den Stand hältst du laufend fest.

=== prompt-uebergabe | Übergabe (Gerüst) | Prompts
## Kontext
## Auftrag (exakt, mit erwartetem Ergebnis)
## Quellen (Pfade, je Aussage belegt oder vermutet)
## Arbeitsbereich und Zielcode
## Gates (mindestens drei, prüfbar)
## Grenzen
## Gelerntes
## Verworfene Wege
## Rückfall

=== prompt-notizkopf | Notizkopf | Prompts
## {datum} {uhrzeit} · {cursor}
