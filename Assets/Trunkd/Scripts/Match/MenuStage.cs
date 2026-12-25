using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Orange Studiobühne hinter dem Hauptmenü, weit unter den Spielfeldern. Eigene Kamera, eigenes Licht,
    /// die Spielkamera ruht solange.
    /// </summary>
    public sealed class MenuStage : MonoBehaviour
    {
        [SerializeField] Camera stageView;
        [SerializeField] Camera gameView;
        [SerializeField] GameObject set;
        [SerializeField] Maps maps;
        [SerializeField] MapLook look = new MapLook();

        public bool IsShown { get; private set; }

        public void Show(bool shown)
        {
            if (shown == IsShown) return;
            IsShown = shown;
            set.SetActive(shown);
            stageView.enabled = shown;
            gameView.enabled = !shown;
            maps.UseLight(shown ? look : null);
        }
    }
}
