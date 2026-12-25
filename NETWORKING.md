# Online-Modus: Entscheidungen

| Thema | Wahl | Grund |
|---|---|---|
| Verbindung | Unity Multiplayer Services mit Relay, Beitritt per Code | funktioniert zwischen zwei Heimnetzen ohne Router-Einstellungen |
| Netcode | Netcode for GameObjects 3.3.1 | vorhandenes Spiel mit Rigidbody-Autos, zwei Freunde, kein Schutz vor Schummeln nötig |
| Wer entscheidet | der Gastgeber (Spieler 1) rechnet Physik, Treffer, Punkte und Ablauf | es gibt nur eine Wahrheit |
| Reaktion beim Gast | `CarPrediction`: fährt sofort los, gleicht Abweichungen sanft aus | NGO bringt keine Vorhersage mit |

Versionen: Unity 6000.7.0f1, `com.unity.netcode.gameobjects` 3.3.1, `com.unity.services.multiplayer` 2.6.0, `com.unity.transport` 6.7.0 (`Packages/packages-lock.json`).

## Was übertragen wird

- **Gast an Gastgeber** (`SteerRpc`, höchstens 50-mal pro Sekunde): die letzten 16 Eingaben mit Schrittnummer. `InputBuffer` spielt pro Physikschritt genau eine ab.
- **Gastgeber an Gast** (`ShowTruthRpc`, höchstens 50-mal pro Sekunde): vollständiger Spielstand (`MatchState`, auch Spielfeld und bereitliegende Schlüssel) und beide Autos (`CarState`, auch der Nitrotank), dazu die Nummer der zuletzt gefahrenen Eingabe. Verlorene Pakete heilt die nächste Nachricht.
- **Gast an Gastgeber, zuverlässig** (`ContinueRpc`): Treffer-Szene überspringen, Revanche.
- Effekte, Sounds, Kamera und Treffer-Szene rechnet jeder PC selbst.

## Regeln beim Ändern

- `OnlineSession.ProtocolVersion` erhöhen, wenn sich Fahrwerte, Regeln oder Nachrichten ändern. Verschiedene Versionen verbinden sich dann nicht.
- `Assets/NetcodeConfig.asset`: „Enable Client Server Bootstrap“ aus und „Physics Run Mode“ auf „User Controlled“ lassen, sonst übernimmt Unity Netcode die Physik.
- Verlässt einer das Match oder bricht die Leitung 10 Sekunden ab, landen beide im Menü. Wiedereinstieg in ein laufendes Match gibt es nicht.

## Geprüft mit zwei verbundenen Instanzen über Relay

Version 1.0: Erstellen, falscher Code, Beitritt, Treffer durch den Gast, ganzes Match, Überspringen und Revanche durch den Gast, Verlassen auf beiden Seiten, Leitungsausfall, erneutes Verbinden. Gemessen mit zusätzlich 40 ms Verzögerung, 10 ms Schwankung und 2 % Paketverlust beim Gast: im Mittel 4 bis 21 cm Abweichung bei bis zu 17 m/s, nach Zusammenstößen kurz bis 1,1 m.

Version 2 der Regeln (Spielzimmer): Erstellen, Beitritt und ein Volltreffer durch den Gast erneut geprüft, Stand und Treffer waren auf beiden Seiten gleich.

Zum Testen in Unity: Window > Multiplayer > Multiplayer Play Mode, zweiten Spieler aktivieren.
