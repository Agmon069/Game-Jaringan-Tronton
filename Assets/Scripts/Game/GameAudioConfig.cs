using UnityEngine;

namespace DiepMultiplayer
{
    [CreateAssetMenu(fileName = "GameAudioConfig", menuName = "Tron Game/Game Audio Config")]
    public class GameAudioConfig : ScriptableObject
    {
        [Header("Background Music")]
        public AudioClip bgmMainMenu;
        public AudioClip bgmInGame;

        [Header("Sound Effects")]
        public AudioClip uiClickChoice;
        public AudioClip crashCollision;
        public AudioClip powerUpPickup;
    }
}
