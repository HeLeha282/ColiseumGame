using System;
using UnityEngine;

namespace ColiseumGame
{
    /// <summary>
    /// Список всех звуков игры: имя файла → клип. Собирается автоматически (Editor/SoundLibraryBuilder) из
    /// Assets/_Project/Audio при любом изменении этой папки. Лежит в Resources/Audio, его находит AudioManager.
    /// </summary>
    public class SoundLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string name;
            /// <summary>Папка относительно Audio: «SFX/Player», «Voice/Hero», «Music».</summary>
            public string folder;
            public AudioClip clip;
        }

        public Entry[] entries = Array.Empty<Entry>();
    }
}
