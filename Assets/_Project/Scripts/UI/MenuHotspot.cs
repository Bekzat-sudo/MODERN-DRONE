using UnityEngine;

namespace ModernDrone.UI
{
    /// <summary>What a workbench object opens when the pilot picks it up.</summary>
    public enum MenuTarget
    {
        Campaign,
        Hangar,
        Range,
        Controls,
        Settings,
        Log,
        Quit,
        Music
    }

    /// <summary>
    /// An object on the main-menu workbench the pilot can interact with (the drone, the map, the goggles, the
    /// transmitter, the wrench, the log book, the power switch). The menu outlines every hotspot so none of them can be
    /// missed — the known weakness of diegetic menus is that the player loses track of what is interactive
    /// (gamedeveloper.com "Diegesis and designing for immersion").
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuHotspot : MonoBehaviour
    {
        public MenuTarget target;
        [Tooltip("Short upper-case caption shown next to the object.")]
        public string label = "";
        [Tooltip("Collider used to outline the object on screen; the object's own collider by default.")]
        public Collider shape;

        void Reset() => shape = GetComponent<Collider>();

        void Awake()
        {
            if (shape == null) shape = GetComponent<Collider>();
        }

        public Bounds WorldBounds => shape != null ? shape.bounds : new Bounds(transform.position, Vector3.one * 0.25f);
    }
}
