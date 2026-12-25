# Trunk'd

Kleines, chaotisches Party-Minispiel für zwei Spieler an einem Bildschirm: Ramm den Gegner hinten in die gelbe Seite und schütze deine eigene.

- **Unity** 6000.7.0f1 (LTS), URP, Input System
- **Szene** `Assets/Trunkd/Scenes/Game.unity`
- **Fahrwerte** `Assets/Trunkd/Settings/CarTuning.asset` – Änderungen wirken sofort, auch im Play Mode
- **Spielregeln** `Assets/Trunkd/Settings/MatchRules.asset` – ganz oben `Winner Rule`: Fahrer oder Kofferraum-Besitzer gewinnt

## Steuerung

| | Spieler 1 (orange) | Spieler 2 (türkis) |
|---|---|---|
| Tastatur | W A S D | Pfeiltasten |
| Gamepad | zweites angeschlossenes | erstes angeschlossenes |

Gamepad: rechter/linker Trigger oder A/B für Gas und Rückwärts, linker Stick oder Steuerkreuz zum Lenken. Die Tastatur funktioniert immer zusätzlich. Treffer-Szene überspringen: Enter, Leertaste oder Start/Y. Revanche nach dem Match: Enter, Leertaste oder Start/A.

## Regeln

- Wer den Gegner mit Mindesttempo, vorwärts oder rückwärts, seitlich im hinteren Bereich (gelbe Fläche) rammt, gewinnt die Runde. Auffahren genau von hinten, Frontalcrashs und Streifen zählen nicht.
- Wer zuerst drei Runden hat, gewinnt das Match. Treffen beide gleichzeitig, wird die Runde wiederholt.
- Abgestürzte Autos kommen nach 1,5 Sekunden zurück und sind kurz geschützt (sie blinken). Ein Absturz kostet keinen Punkt.
- Nach 60 Sekunden schrumpft die Arena auf die Hälfte.

## Aufbau

| Ordner in `Assets/Trunkd/Scripts` | Aufgabe |
|---|---|
| `Vehicle` | Fahrphysik, Fahrwerte, Rad- und Karosseriebewegung |
| `Input` | Tastatur und Gamepads den Spielern zuordnen |
| `Hits` | Treffererkennung an den hinteren Seiten |
| `Effects` | Treffer-Moment, Sounds |
| `Match` | Regeln, Punktestand, Rundenablauf, HUD (Aussehen in `Assets/Trunkd/UI`) |
| `Arena` | Prellböcke, Wiedereinsetzen nach Absturz, Schrumpfen |
| `Camera` | Kamera, die beide Autos im Bild hält |
| `Common` | Farbpalette |

`Tools/BuildScene.cs` baut Materialien, Auto-Prefab und Szene neu auf. Es überschreibt dabei Handänderungen an der Szene, aber nichts im Ordner `Settings`.

`Tools/make_sounds.py` berechnet alle Sounds neu (Python mit numpy).

Tests: Window > General > Test Runner > PlayMode.

## Geplant

- Stadion rund um die Arena statt Abgrund: Niemand fällt mehr heraus, Absturz und Wiedereinsetzen entfallen.
