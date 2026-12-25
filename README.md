# Trunk'd

Kleines, chaotisches Party-Minispiel im Autoscooter für zwei Spieler an einem Bildschirm: Ramm den Gegner hinten in die gelbe Seite und schütze deine eigene.

- **Unity** 6000.7.0f1 (LTS), URP, Input System
- **Szene** `Assets/Trunkd/Scenes/Game.unity`
- **Fahrwerte** `Assets/Trunkd/Settings/CarTuning.asset` – Änderungen wirken sofort, auch im Play Mode
- **Spielregeln** `Assets/Trunkd/Settings/MatchRules.asset` – ganz oben `Winner Rule`: Fahrer oder Kofferraum-Besitzer gewinnt

## Spielen

`Builds/Windows/Trunkd.exe` starten. Zum Weitergeben den ganzen Ordner `Builds/Windows` kopieren, die `.exe` allein reicht nicht. Der Ordner liegt nicht in git, neu bauen geht mit:

    unity command script run --file Tools/BuildScene.cs --entry BuildScene.WindowsBuild --timeout 600

oder in Unity über File > Build Profiles.

## Steuerung

| | Spieler 1 (orange) | Spieler 2 (türkis) |
|---|---|---|
| Tastatur | W A S D | Pfeiltasten |
| Gamepad | zweites angeschlossenes | erstes angeschlossenes |

Gamepad: rechter/linker Trigger oder A/B für Gas und Rückwärts, linker Stick oder Steuerkreuz zum Lenken. Die Tastatur funktioniert immer zusätzlich. Menü: W/S oder Pfeiltasten und Enter, Gamepad oder Maus. Pause: Esc oder Start. Treffer-Szene überspringen: Enter, Leertaste oder Start/Y. Revanche nach dem Match: Enter, Leertaste oder Start/A.

## Regeln

- Wer den Gegner mit Mindesttempo, vorwärts oder rückwärts, seitlich im hinteren Bereich (gelbe Fläche) rammt, gewinnt die Runde. Auffahren genau von hinten, Frontalcrashs und Streifen zählen nicht.
- Wer zuerst drei Runden hat, gewinnt das Match. Treffen beide gleichzeitig, wird die Runde wiederholt.
- Eine Bande umgibt die Arena, niemand kann herausfallen. Gerät ein Auto doch einmal dahinter, kommt es nach 1,5 Sekunden zurück und ist kurz geschützt (es blinkt).
- Nach 60 Sekunden rückt die Bande nach innen, bis die Arena halb so breit ist.

## Aufbau

| Ordner in `Assets/Trunkd/Scripts` | Aufgabe |
|---|---|
| `Vehicle` | Fahrphysik, Fahrwerte, Rad- und Karosseriebewegung, Funken am Stromabnehmer |
| `Input` | Tastatur und Gamepads den Spielern zuordnen |
| `Hits` | Treffererkennung an den hinteren Seiten |
| `Effects` | Treffer-Moment, Sounds |
| `Match` | Regeln, Punktestand, Rundenablauf, HUD, Startmenü und Pause (Aussehen in `Assets/Trunkd/UI`) |
| `Arena` | Bande, Schrumpfen, Prellböcke, Aufstellen der Autos, Publikum, Lichterketten und Scheinwerfer |
| `Camera` | Kamera, die beide Autos im Bild hält |
| `Common` | Farbpalette |

`Tools/BuildScene.cs` baut Materialien, Auto-Prefab und Szene neu auf. Es überschreibt dabei Handänderungen an der Szene, aber nichts im Ordner `Settings`.

`Tools/make_models.py` baut alle Modelle und das Programmsymbol neu: `blender -b --factory-startup -P Tools/make_models.py`

`Tools/make_sounds.py` berechnet alle Sounds neu (Python mit numpy).

Tests: Window > General > Test Runner > PlayMode.
