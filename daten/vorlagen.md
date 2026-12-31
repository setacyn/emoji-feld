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
