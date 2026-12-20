using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Audio
{
    /// <summary>
    /// Непрерывный фоновый звук локации с мягким нарастанием громкости.
    /// Не допускает одновременного воспроизведения нескольких копий одного и того же клипа;
    /// отключается снятием флажка компонента.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class AmbientAudioLoop : MonoBehaviour
    {
        private static readonly HashSet<AudioClip> PlayingClips = new HashSet<AudioClip>();

        [Tooltip("Фоновый клип. Если пусто — компонент ничего не воспроизводит.")]
        [SerializeField] private AudioClip clip;

        [Tooltip("Громкость фонового звука.")]
        [SerializeField, Range(0f, 1f)] private float volume = 0.45f;

        [Tooltip("Зацикливать воспроизведение.")]
        [SerializeField] private bool loop = true;

        [Tooltip("Время плавного нарастания громкости при запуске, секунды.")]
        [SerializeField, Min(0f)] private float fadeInDuration = 1.5f;

        private AudioSource source;
        private bool isRegistered;
        private float fadeElapsed;

        /// <summary>
        /// Сбрасывает реестр клипов при запуске Play Mode без перезагрузки домена.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            PlayingClips.Clear();
        }

        /// <summary>
        /// Кэширует и настраивает источник звука.
        /// </summary>
        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }

        /// <summary>
        /// Запускает воспроизведение, если этот клип ещё не звучит из другого источника.
        /// </summary>
        private void OnEnable()
        {
            if (clip == null)
            {
                Debug.LogWarning($"{nameof(AmbientAudioLoop)} on '{name}': no AudioClip assigned.", this);
                return;
            }

            if (!PlayingClips.Add(clip))
            {
                Debug.LogWarning($"{nameof(AmbientAudioLoop)} on '{name}': clip '{clip.name}' is already playing; duplicate skipped.", this);
                return;
            }

            isRegistered = true;
            StartPlayback();
        }

        /// <summary>
        /// Останавливает звук и освобождает клип в реестре.
        /// </summary>
        private void OnDisable()
        {
            if (!isRegistered)
            {
                return;
            }

            source.Stop();
            PlayingClips.Remove(clip);
            isRegistered = false;
        }

        /// <summary>
        /// Плавно поднимает громкость до заданной после запуска; на паузе нарастание замирает вместе со звуком.
        /// </summary>
        private void Update()
        {
            if (!isRegistered || fadeElapsed >= fadeInDuration)
            {
                return;
            }

            fadeElapsed += Time.deltaTime;
            source.volume = volume * Mathf.Clamp01(fadeElapsed / Mathf.Max(fadeInDuration, 0.0001f));
        }

        /// <summary>
        /// Применяет изменения громкости и зацикливания из Inspector во время воспроизведения.
        /// </summary>
        private void OnValidate()
        {
            if (source != null && isRegistered)
            {
                source.loop = loop;
                if (fadeElapsed >= fadeInDuration)
                {
                    source.volume = volume;
                }
            }
        }

        /// <summary>
        /// Настраивает источник и начинает воспроизведение с нулевой громкости.
        /// </summary>
        private void StartPlayback()
        {
            source.clip = clip;
            source.loop = loop;
            fadeElapsed = 0f;
            source.volume = fadeInDuration > 0f ? 0f : volume;
            source.Play();
        }
    }
}
