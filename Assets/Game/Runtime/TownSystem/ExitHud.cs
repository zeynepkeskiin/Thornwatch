using TMPro;
using UnityEngine;

namespace Game.Runtime.TownSystem
{
    /// <summary>One on-screen label naming the exit the player is standing in.</summary>
    public sealed class ExitHud : MonoBehaviour
    {
        [SerializeField] private TMP_Text _label;
        [SerializeField] private GameObject _panel;

        private string _current;

        public void Init()
        {
            Hide(_current);
        }

        public void DeInit()
        {
            Hide(_current);
        }

        public void Show(string destination)
        {
            _current = destination;
            _label.text = destination;
            _panel.SetActive(true);
        }

        public void Hide(string destination)
        {
            if (_current != destination)
            {
                return;
            }

            _current = null;
            _panel.SetActive(false);
        }
    }
}
