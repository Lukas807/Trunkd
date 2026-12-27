# Assets und Lizenzen

| Was | Quelle | Lizenz |
|---|---|---|
| Modelle in `Assets/Trunkd/Models` (Aufzieh-Scooter, Donut-Luftring, Teppich, Bauklötze, Stapeltürme, Bücher, Stifte, Murmeln, Sofa, Karton, Watte, Menübühne, Knall, Sterne, Schrauben) | mit Blender per Skript gebaut (`Tools/make_models.py`) | selbst erstellt |
| Figuren in `Drivers` und `Fans` (Boller, Frieda, Frosch und Ente, am Steuer und als Zuschauer) | mit Blender per Skript gebaut (`Tools/make_drivers.py`), Aussehen nach den Vorlagen des Projektinhabers | selbst erstellt |
| Fell, Teppichflor und Rasen: Shader `Assets/Trunkd/Shaders/Fluff.shader` | im Projekt geschrieben | selbst erstellt |
| Modelle der Spielfelder in `Kitchen`, `Bath`, `Sandbox`, `Desk` und `Boost` (Küchentisch, Badewanne, Sandkasten, Nachtschicht, Schlüssel, Nitroflamme) | mit Blender per Skript gebaut (`Tools/make_maps.py`) | selbst erstellt |
| Modelle und Texturen in `Assets/Trunkd/MapPack` (Billardtisch, Plattenspieler, Flipper, Pizza, Modelleisenbahn) | vom Projektinhaber als Kartenpaket geliefert, mit KI erstellt. Für das Spiel nur vergrößert, die Schienen abgeflacht (`Modelleisenbahn_Flach`) und die Schranken in Arm und Pfosten geteilt (`Schranke_*`) | Projektinhaber |
| Pfützen und Kollisionsformen (`Puddle_*`, `Cylinder_*`, `Slice_*`, `Crust_*`, `Sling_*`, `*_Hull`, `Panel_*`) in `Assets/Trunkd/Models` | im Projekt berechnet (`Tools/BuildScene.cs`) | selbst erstellt |
| Programmsymbol und Porträts in `Assets/Trunkd/Icon` | im Spiel aus den eigenen Modellen fotografiert (`Tools/Portraits.cs`), Zielscheibe gerechnet (`Tools/make_textures.py`) | selbst erstellt |
| Texturen in `Assets/Trunkd/Textures` (Dielen, Maserung, Flausch, Fliesen, Schneidematte, Sand) | rechnerisch erzeugt (`Tools/make_textures.py`) | selbst erstellt |
| Spiegelung `Assets/Trunkd/Materials/RoomReflection.cubemap` | im Projekt berechnet (`Tools/BuildScene.cs`) | selbst erstellt |
| Sounds in `Assets/Trunkd/Audio` | Einzelaufnahmen mit ElevenLabs Sound Effects (Modell v3) erzeugt (liegen in `Tools/SoundSources`), daraus mit `Tools/make_sounds.py` gestimmt, gemischt und in der Lautstärke angeglichen | Nutzungsbedingungen von ElevenLabs, erzeugt mit einem bezahlten Tarif (Creator) |
| Schrift `Assets/Trunkd/UI/Fonts/LilitaOne-Regular.ttf` | [Google Fonts: Lilita One](https://github.com/google/fonts/tree/main/ofl/lilitaone) | SIL Open Font License 1.1, Text liegt daneben |
| Schrift `Assets/Trunkd/UI/Fonts/Baloo2.ttf` | [Google Fonts: Baloo 2](https://github.com/google/fonts/tree/main/ofl/baloo2) | SIL Open Font License 1.1, Text liegt daneben |

Aus „You Suck at Parking“ wurde nichts übernommen.
