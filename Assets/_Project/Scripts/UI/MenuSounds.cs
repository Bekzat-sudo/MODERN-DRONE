using System.Collections.Generic;
using UnityEngine;

namespace ModernDrone.UI
{
    /// <summary>
    /// The bench's handling sounds. Moving the cursor onto an object plays what that object sounds like when a hand
    /// touches it: paper on the map and the log book, steel on the wrench, a detent on the radio, a gimbal returning
    /// to centre on the transmitter. Picking one up adds a soft knock off the bench top.
    ///
    /// The point is to tell the objects apart without looking: a diegetic menu loses the player when every control
    /// answers the same way, so each one answers in its own material. The takes are real recordings, public domain
    /// (CC0) from freesound.org, cut to the length of a response by Tools/Audio/menu_sfx.py into
    /// Resources/Audio/Menu and loaded by name.
    /// </summary>
    public sealed class MenuSounds
    {
        const string Folder = "Audio/Menu/";

        /// <summary>The take each object answers with.</summary>
        static readonly Dictionary<MenuTarget, string> Takes = new Dictionary<MenuTarget, string>
        {
            { MenuTarget.Campaign, "menu_map" },         // the topo sheet dragged over the boards
            { MenuTarget.Hangar, "menu_drone" },         // a carbon frame tapped, one blade ticking round
            { MenuTarget.Range, "menu_goggles" },        // foam and a plastic shell
            { MenuTarget.Controls, "menu_transmitter" }, // a stick let go against its stop
            { MenuTarget.Settings, "menu_wrench" },      // steel on wood
            { MenuTarget.Log, "menu_log" },              // a thicker, shorter page
            { MenuTarget.Quit, "menu_switch" },          // the toggle thrown
            { MenuTarget.Music, "menu_radio" },          // a detent on the tuning knob
        };

        readonly Dictionary<MenuTarget, AudioClip> _clips = new Dictionary<MenuTarget, AudioClip>();
        readonly AudioSource _source;
        AudioClip _select;
        float _last = -1f;

        /// <summary>Two hovers closer together than this are one movement of the hand, not two touches.</summary>
        const float MinGap = 0.07f;

        public MenuSounds(GameObject owner)
        {
            _source = owner.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f; // the bench is a hand's reach away; no distance roll-off
            _source.volume = 0.5f;
            _source.ignoreListenerPause = true;
            foreach (var take in Takes)
            {
                var clip = Resources.Load<AudioClip>(Folder + take.Value);
                if (clip != null) _clips[take.Key] = clip;
            }
            _select = Resources.Load<AudioClip>(Folder + "menu_select");
        }

        /// <summary>The cursor has come to rest on another object.</summary>
        public void Hover(MenuTarget target)
        {
            if (!_clips.TryGetValue(target, out var clip) || clip == null) return;
            Play(clip, 0.75f);
        }

        /// <summary>An object has been picked up: its own sound plus the knock of leaving the bench.</summary>
        public void Select(MenuTarget target)
        {
            if (_clips.TryGetValue(target, out var clip) && clip != null) Play(clip, 1f);
            if (_select != null) _source.PlayOneShot(_select, 0.5f);
        }

        void Play(AudioClip clip, float volume)
        {
            if (Time.unscaledTime - _last < MinGap) return;
            _last = Time.unscaledTime;
            // A touch is never twice the same; a few per cent of pitch keeps repeated hovers from sounding mechanical.
            _source.pitch = Random.Range(0.94f, 1.06f);
            _source.PlayOneShot(clip, volume);
        }
    }
}
