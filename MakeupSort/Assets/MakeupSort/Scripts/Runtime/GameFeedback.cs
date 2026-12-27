using System;
using MakeupSort.Core;
using UnityEngine;

namespace MakeupSort.Runtime
{
    public enum FeedbackCue
    {
        PickUp,
        Land,
        BoxComplete,
        Reject,
        LevelComplete,
        Click,
        Reveal,
        Undo,
        AddBox
    }

    /// <summary>声音和震动的唯一出口。设置开关只在这里生效，不影响调用方。</summary>
    public sealed class GameFeedback : MonoBehaviour
    {
        // 一叠最多连续落入 3 件，再叠加单盒完成和通关音。
        const int VoiceCount = 8;

        // 三件连落、单盒完成和通关音叠在一起时，留出余量避免爆音。
        const float SoundVolume = 0.7f;

        readonly AudioSource[] voices = new AudioSource[VoiceCount];
        GameSkin skin;
        PlaySettings settings;
        int nextVoice;

        /// <summary>实际播出声音时触发，带音高倍率。</summary>
        public event Action<FeedbackCue, float> SoundPlayed;

        /// <summary>实际触发震动时触发。</summary>
        public event Action<FeedbackCue> HapticPlayed;

        internal static GameFeedback Create(Transform parent, GameSkin skin, PlaySettings settings)
        {
            var view = new GameObject("Feedback").AddComponent<GameFeedback>();
            view.transform.SetParent(parent, false);
            view.skin = skin;
            view.settings = settings;
            for (var i = 0; i < VoiceCount; i++)
            {
                view.voices[i] = view.AddSource();
                view.voices[i].volume = SoundVolume;
            }

            return view;
        }

        internal void PickUp() => PlaySound(FeedbackCue.PickUp, skin.pickup);

        internal void Land(float pitch)
        {
            PlaySound(FeedbackCue.Land, skin.land, pitch);
            PlayHaptic(FeedbackCue.Land, Haptics.Light);
        }

        internal void BoxComplete()
        {
            PlaySound(FeedbackCue.BoxComplete, skin.boxComplete);
            PlayHaptic(FeedbackCue.BoxComplete, Haptics.Medium);
        }

        internal void Reject() => PlaySound(FeedbackCue.Reject, skin.reject);

        internal void LevelComplete() => PlaySound(FeedbackCue.LevelComplete, skin.levelComplete);

        /// <summary>按钮点击。盘面上的盒子不走这里。</summary>
        internal void Click() => PlaySound(FeedbackCue.Click, skin.click);

        /// <summary>问号揭晓。</summary>
        internal void Reveal() => PlaySound(FeedbackCue.Reveal, skin.reveal);

        /// <summary>撤回的口红飞回原盒。</summary>
        internal void Undo() => PlaySound(FeedbackCue.Undo, skin.undo);

        /// <summary>新空盒放到台面。</summary>
        internal void AddBox() => PlaySound(FeedbackCue.AddBox, skin.addBox);

        void PlaySound(FeedbackCue cue, AudioClip clip, float pitch = 1f)
        {
            if (!settings.sfxEnabled)
            {
                return;
            }

            var voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % VoiceCount;
            voice.clip = clip;
            voice.pitch = pitch;
            voice.Play();
            SoundPlayed?.Invoke(cue, pitch);
        }

        void PlayHaptic(FeedbackCue cue, Action play)
        {
            if (settings.hapticsEnabled)
            {
                play();
                HapticPlayed?.Invoke(cue);
            }
        }

        AudioSource AddSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }
    }
}
