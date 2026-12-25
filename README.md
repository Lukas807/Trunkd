# Trunk'd

Kleines, chaotisches Party-Minispiel für zwei Spieler, an einem Bildschirm oder online: Boller und Frieda rammen sich mit Aufzieh-Scootern durchs Spielzimmer. Düse dem Gegner mit Vollgas in die Seite!

- **Unity** 6000.7.0f1 (LTS), URP, Input System
- **Szene** `Assets/Trunkd/Scenes/Game.unity`
- **Fahrwerte** `Assets/Trunkd/Settings/CarTuning.asset` – Änderungen wirken sofort, auch im Play Mode
- **Spielregeln** `Assets/Trunkd/Settings/MatchRules.asset` – ganz oben `Winner Rule`: der Rammende oder der Gerammte gewinnt

## Herunterladen und spielen (Windows)

1. Auf der GitHub-Seite rechts unter **Releases** die Datei `Trunkd-Windows.zip` herunterladen.
2. Die ZIP-Datei komplett entpacken.
3. `Trunkd.exe` starten. Windows warnt eventuell, weil das Spiel nicht signiert ist: „Weitere Informationen“ > „Trotzdem ausführen“.

### Online gegeneinander

1. Beide brauchen dieselbe Version und Internet.
2. Einer wählt **Online spielen > Spiel erstellen** und schickt den Code an den anderen.
3. Der andere wählt **Online spielen > Mit Code beitreten** und tippt den Code ein. Das Match startet von selbst.

Am Router muss nichts eingestellt werden, ein Konto ist nicht nötig. Die Verbindung läuft über Unitys Vermittlungsserver. Unity vergibt dafür eine anonyme Spielerkennung und sieht wie jeder Online-Dienst die IP-Adresse.

## Selbst bauen

Das fertige Spiel landet in `Builds/Windows`. Der Ordner liegt nicht in git, bauen geht mit:

    unity command script run --file Tools/BuildScene.cs --entry BuildScene.WindowsBuild --timeout 600

oder in Unity über File > Build Profiles.

## Steuerung

| | Spieler 1: Boller (rot) | Spieler 2: Frieda (blau) |
|---|---|---|
| Tastatur | W A S D | Pfeiltasten |
| Gamepad | zweites angeschlossenes | erstes angeschlossenes |

Online steuert jeder sein Auto mit WASD, Pfeiltasten oder Gamepad. Esc öffnet dort das Menü, das Match läuft aber weiter.

Gamepad: rechter/linker Trigger oder A/B für Gas und Rückwärts, linker Stick oder Steuerkreuz zum Lenken. Die Tastatur funktioniert immer zusätzlich. Menü: W/S oder Pfeiltasten und Enter, Gamepad oder Maus. Pause: Esc oder Start. Treffer-Szene überspringen: Enter, Leertaste oder Start/Y. Revanche nach dem Match: Enter, Leertaste oder Start/A.

## Regeln

- Nur ein **Volltreffer** gewinnt die Runde: mit Schwung und ziemlich gerade in die linke oder rechte Seite des Gegners, vorwärts oder rückwärts. Heck und Nase zählen nie.
- Alles andere ist nur ein Rempler: „gestreift“ (kurzes Quietschen, der Kopf nickt) oder „satt“ (dumpfer Schlag, Sterne, beide prallen ab).
- Wer scharf lenkt oder hart bremst, rutscht: Die Reifen quietschen, qualmen und ziehen Spuren.
- Wer zuerst drei Runden hat, gewinnt das Match. Treffen beide gleichzeitig, wird die Runde wiederholt.
- Eine Mauer aus Bauklötzen umgibt die Arena, niemand kann herausfallen. Gerät ein Auto doch einmal dahinter, kommt es nach 1,5 Sekunden zurück und ist kurz geschützt (es blinkt).
- Nach 60 Sekunden rücken die Klötze nach innen, bis die Arena halb so breit ist.

## Aufbau

| Ordner in `Assets/Trunkd/Scripts` | Aufgabe |
|---|---|
| `Vehicle` | Fahrphysik, Fahrwerte, wackelnde Köpfe und Luftringe, Reifenspuren, Qualm, Motor- und Reifengeräusche |
| `Input` | Tastatur und Gamepads den Spielern zuordnen |
| `Hits` | Bewertung der Zusammenstöße: gestreift, satt oder Volltreffer |
| `Effects` | Knockout-Szene, Rempler-Effekte, Sounds |
| `Match` | Regeln, Punktestand, Rundenablauf, HUD, Startmenü und Pause (Aussehen in `Assets/Trunkd/UI`) |
| `Arena` | Mauer aus Bauklötzen, Schrumpfen, Stapeltürme, Aufstellen der Autos |
| `Online` | Spiel erstellen und beitreten, Abgleich zwischen beiden PCs (siehe `NETWORKING.md`) |
| `Camera` | Kamera, die beide Autos im Bild hält |
| `Common` | Farbpalette, Namen der Fahrer |

`Tools/BuildScene.cs` baut Materialien, Auto-Prefab und Szene neu auf. Es überschreibt dabei Handänderungen an der Szene, aber nichts im Ordner `Settings`.

`Tools/make_models.py` baut alle Modelle, die Porträts und das Programmsymbol neu: `blender -b --factory-startup -P Tools/make_models.py`

`Tools/make_textures.py` berechnet die Texturen neu (Python mit numpy, zum Beispiel das aus Blender).

Tests: Window > General > Test Runner > PlayMode.
