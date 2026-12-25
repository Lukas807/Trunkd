using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>Schaltet zwischen den Spielfeldern um und passt Licht, Kamera und Autos daran an.</summary>
    [DefaultExecutionOrder(-20)]
    public sealed class Maps : MonoBehaviour
    {
        [SerializeField] ArenaMap[] maps;
        [SerializeField] CarController[] cars;
        [SerializeField] PartyCamera view;
        [SerializeField] SkidMarks marks;
        [SerializeField] Light sun;
        [SerializeField] Light fill;

        public int Index { get; private set; } = -1;
        public int Count => maps.Length;
        public ArenaMap Current => maps[Mathf.Max(0, Index)];
        public ArenaMap[] All => maps;

        void Awake() => Show(0);

        public void Show(int index)
        {
            index = Mathf.Clamp(index, 0, maps.Length - 1);
            if (index == Index) return;
            Index = index;
            for (int i = 0; i < maps.Length; i++) maps[i].gameObject.SetActive(i == index);

            Current.Cars = cars;
            UseLight(null);
            view.SetArena(Current.outline.Reach + 1f);
            marks.SetLook(Current.look.skidColor, Current.look.trackLifetime);
            foreach (CarController car in cars)
            {
                car.Map = Current;
                car.GetComponent<SkidEffects>().SetGround(Current.look);
                car.GetComponent<CarSounds>().SetSkidSound(Current.look.skidSound);
                car.GetComponent<CarLights>().Set(Current.look.headlights);
            }
        }

        /// <summary>Licht der Menübühne. null = wieder das Licht des Spielfelds.</summary>
        public void UseLight(MapLook special)
        {
            Light(special ?? Current.look);
        }

        void Light(MapLook look)
        {
            sun.color = look.sunColor;
            sun.intensity = look.sunIntensity;
            sun.transform.rotation = Quaternion.Euler(look.sunAngles.x, look.sunAngles.y, 0f);
            fill.color = look.fillColor;
            fill.intensity = look.fillIntensity;
            RenderSettings.ambientSkyColor = look.ambientTop;
            RenderSettings.ambientEquatorColor = look.ambientMiddle;
            RenderSettings.ambientGroundColor = look.ambientGround;
            RenderSettings.reflectionIntensity = look.reflections;
            view.GetComponent<Camera>().backgroundColor = look.background;
        }
    }
}
