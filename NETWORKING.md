# Online-Modus: Entscheidungen

| Thema | Wahl | Grund |
|---|---|---|
| Verbindung | Unity Multiplayer Services mit Relay, bis zu vier Spieler, Beitritt per Code | funktioniert zwischen Heimnetzen ohne Router-Einstellungen |
| Netcode | Netcode for GameObjects 3.3.1 | vorhandenes Spiel mit Rigidbody-Autos, bis zu vier Freunde, kein Schutz vor Schummeln nötig |
| Wer entscheidet | der Gastgeber (Spieler 1) rechnet Physik, Treffer, Punkte und Ablauf | es gibt nur eine Wahrheit |
| Ausscheiden | wer gerammt wird, ist raus, der Letzte bekommt den Punkt | kurze Runden, jeder kämpft gegen jeden |
| Reaktion beim Gast | `CarPrediction`: fährt sofort los, gleicht Abweichungen sanft aus | NGO bringt keine Vorhersage mit |

Versionen: Unity 6000.7.0f1, `com.unity.netcode.gameobjects` 3.3.1, `com.unity.services.multiplayer` 2.6.0, `com.unity.transport` 6.7.0 (`Packages/packages-lock.json`).

## Warteraum und Plätze

- Der Gastgeber sitzt auf Platz 0. `OnlineMatch.Welcome` gibt jedem Gast den ersten freien Platz, der Platz bestimmt die Figur. Niemand rutscht nach, wenn einer geht.
- Die Plätze und „hat begonnen“ stehen in der NetworkVariable `Room`. Wer beitritt, während das Match läuft, schaut bis zum Rundenende zu.
- Verlässt ein Gast das Match, verschwindet sein Auto sofort. Übrig bleiben müssen zwei, sonst endet das Match. Die Sitzung bleibt bis dahin offen, darum gilt der Code auch für Nachzügler und zum Wiedereinsteigen.

## Was übertragen wird

- **Gast an Gastgeber** (`SteerRpc`, höchstens 50-mal pro Sekunde): die letzten 16 Eingaben mit Schrittnummer. `InputBuffer` spielt pro Physikschritt genau eine ab.
- **Gastgeber an alle Gäste** (`ShowTruthRpc`, höchstens 50-mal pro Sekunde): vollständiger Spielstand (`MatchState`, auch Spielfeld und bereitliegende Schlüssel) und alle Autos, die noch fahren (`CarState`, auch der Nitrotank), dazu je Platz die Nummer der zuletzt gefahrenen Eingabe. Verlorene Pakete heilt die nächste Nachricht.
- **Gast an Gastgeber, zuverlässig** (`ContinueRpc`): Treffer-Szene überspringen, Revanche.
- Effekte, Sounds, Kamera und Treffer-Szene rechnet jeder PC selbst.

## Regeln beim Ändern

- Startplätze werden nicht verschickt, nur die Losnummer der Runde (`MatchState.Luck`). Jeder lost damit dieselben Plätze aus. Auch Reihenfolge und Richtung der Pizzastücke hängen daran.
- Zug, Plattenteller, Tonarm, Flipperfinger und Pizzastücke hängen nur an der Uhr der Runde (`MatchState.MapClock`). Gäste gleichen diese Uhr sanft an.
- Kugeln rechnet jeder selbst mit, der Gastgeber schickt mit jedem Stand Ort und Tempo (`BallState`) zur Korrektur. Ob eine Kugel gefallen ist, entscheidet nur er.
- `OnlineSession.ProtocolVersion` erhöhen, wenn sich Fahrwerte, Regeln oder Nachrichten ändern. Verschiedene Versionen verbinden sich dann nicht.
- `Assets/NetcodeConfig.asset`: „Enable Client Server Bootstrap“ aus und „Physics Run Mode“ auf „User Controlled“ lassen, sonst übernimmt Unity Netcode die Physik.
- Bricht die Leitung eines Gasts 10 Sekunden ab, gilt er als gegangen. Verschwindet der Gastgeber, landen alle im Menü.

## Geprüft mit verbundenen Instanzen über Relay

Neue Karten (Protokoll 6), drei Fenster auf einem PC, alle fünf Karten je eine Runde: Startplätze, Losnummern, Stürze und gefallene Kugeln stimmten überall überein. Bei gleicher Rundenuhr standen Zug, Teller, Tonarm und Finger im Mittel 0 bis 2 cm auseinander, Billardkugeln unter 1 cm, das eigene Auto auf dem Flipper 22 bis 32 cm. Vorher waren es dort über 1,2 m, weil ein alter Stand des Gastgebers die Benommenheit nach einem Abpraller aufhob (`CarPrediction.TryCorrectStun`).

Vier Spieler (Protokoll 5), fünf Fenster auf einem PC: Warteraum mit vier Leuten, ein Fünfter wird abgewiesen, ein Gast geht mitten in der Runde, der Fünfte rückt nach und fährt ab der nächsten Runde mit, Matchende, Revanche durch einen Gast, Gastgeber verlässt das Spiel. Spielstand, Ausgeschiedene und Runden stimmten auf allen Bildschirmen überein, jede Änderung kam nach höchstens 0,1 s an. Nicht geprüft: vier verschiedene Internetanschlüsse und eine schlechte Leitung zu viert.

Zu zweit:

Version 1.0: Erstellen, falscher Code, Beitritt, Treffer durch den Gast, ganzes Match, Überspringen und Revanche durch den Gast, Verlassen auf beiden Seiten, Leitungsausfall, erneutes Verbinden. Gemessen mit zusätzlich 40 ms Verzögerung, 10 ms Schwankung und 2 % Paketverlust beim Gast: im Mittel 4 bis 21 cm Abweichung bei bis zu 17 m/s, nach Zusammenstößen kurz bis 1,1 m.

Version 2 der Regeln (Spielzimmer): Erstellen, Beitritt und ein Volltreffer durch den Gast erneut geprüft, Stand und Treffer waren auf beiden Seiten gleich.

Zum Testen in Unity: Window > Multiplayer > Multiplayer Play Mode, zweiten Spieler aktivieren.
