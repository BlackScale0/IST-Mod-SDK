using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class GTIMapMarker : MonoBehaviour
{
    public enum Kind
    {
        // NOTE: these values are serialized into authored custom maps. Only ever APPEND new
        // kinds; never reorder or reuse a number or existing maps will place the wrong object.
        PlayerSpawn = 0,
        SecurityCamera = 1,
        LootSpawn = 2,
        ExtractionVan = 3,
        SecurityComputer = 4, // Dummy_Computer   — CCTV monitor the detained player / free players watch.
        DetentionChair = 5,   // Dummy_DetainedChair — chair a cop sits an arrested player in.
        FireAlarm = 6,        // Dummy_FireAlarm  — pull switch that triggers the mall fire alarm.
        GarbageBin = 7,       // Dummy_GarbageBin — hideable dumpster (small or large, see binType).
        StoreAlarm = 8,       // Dummy_StoreAlarm — anti-theft scanner gate for a shop doorway.
        CardboardBox = 9,     // Dummy_CardboardBox — carryable box that smashes into loot when thrown.
        CardboardPallet = 10, // Dummy_CardboardPallet — pallet of boxes, a two-player haul.
        VendingMachine = 11,  // Dummy_VendingMachine — snack and gear machine players spend money at.
        ShoppingCart = 12,    // Dummy_ShoppingCart — one working shopping cart, there from the round start.
        Trolley = 13,         // Dummy_Trolley — one warehouse trolley (slower, takes haul items).
        ShoppingCartSpawner = 14, // Dummy_ShoppingCartSpawner — cart corral that rolls a few carts each round.
    }

    /// <summary>Which dumpster prefab a <see cref="Kind.GarbageBin"/> marker becomes.</summary>
    public enum BinType
    {
        Small = 0, // Holds one player; a newcomer boots the current occupant out.
        Large = 1, // Holds unlimited players.
    }

    /// <summary>
    /// Which item sizes a <see cref="Kind.LootSpawn"/> point is allowed to hold. A bit flag so one
    /// point can accept several sizes (e.g. Carry + Haul but no Pocket). Loot whose item size isn't
    /// in this mask is never rolled at this point.
    /// </summary>
    [System.Flags]
    public enum LootSizeMask
    {
        Pocket = 1 << 0, // Small pocketable items.
        Carry = 1 << 1,  // Two-handed carry items.
        Haul = 1 << 2,   // Large two-player haul items.
    }

    /// <summary>Which cardboard box a <see cref="Kind.CardboardBox"/> marker becomes. The four real
    /// boxes are different sizes, so the dummy changes shape to match the one you pick.</summary>
    public enum BoxVariant
    {
        Random = 0,    // One of the four, chosen when the round starts.
        LargeFlat = 1, // 1.27 x 0.81 m, lies flat, 0.26 m tall.
        Medium = 2,    // About 0.58 x 0.59 m and 0.56 m tall.
        Wide = 3,      // 0.84 x 0.38 m, 0.60 m tall.
        SmallFlat = 4, // 0.72 x 0.47 m, 0.32 m tall.
    }

    public const LootSizeMask AllLootSizes = LootSizeMask.Pocket | LootSizeMask.Carry | LootSizeMask.Haul;

    [Tooltip("What real game object this dummy is replaced with at runtime.")]
    public Kind kind = Kind.PlayerSpawn;

    [Header("Loot Spawn")]
    [Tooltip("Relative chance this point is chosen when the game thins loot to its per-round budget. Higher = more likely to hold an item.")]
    [Min(0f)] public float lootWeight = 1f;
    [Tooltip("Which item sizes this point may spawn. Multi-select: a point can allow several sizes " +
             "(e.g. Carry + Haul but no Pocket). Loot whose size isn't ticked is never rolled here. " +
             "Default is all sizes.")]
    public LootSizeMask lootSizes = AllLootSizes;

    [Header("Security Camera")]
    [Tooltip("How far the camera can see, in metres. The runtime SecurityCamera uses this as its detection range.")]
    [Min(1f)] public float cameraDetectionRange = 18f;

    [Header("Garbage Bin")]
    [Tooltip("Small = one-player dumpster (a newcomer evicts the occupant). Large = unlimited capacity.")]
    public BinType binType = BinType.Small;

    [Header("Cardboard Box")]
    [Tooltip("Which of the four real cardboard boxes this becomes, or Random. The dummy changes shape to match. " +
             "The box is dropped so it rests flat on whatever is under the marker.")]
    public BoxVariant boxVariant = BoxVariant.Random;

#if UNITY_EDITOR
    // The GarbageBin dummy carries both dumpster shapes as children named Visual_Small and
    // Visual_Large. Show the one that matches Bin Type, so the dummy is the size the real bin will be.
    // Editor only, and children may be absent (older dummies), in which case nothing happens.
    private void OnValidate()
    {
        if (kind != Kind.GarbageBin && kind != Kind.CardboardBox) return;
        // Not safe to change the hierarchy from inside OnValidate; do it on the next editor tick.
        EditorApplication.delayCall += ApplyVariantVisual;
    }

    /// <summary>
    /// The way the real object faces, which is what the gizmo arrow shows. The game places every real
    /// object with exactly this marker's rotation, so nothing is flipped at runtime. Most things face
    /// along the marker's +Z (the blue axis), but two of the real prefabs were modelled the other way:
    /// a fire alarm's handle faces -Z and a dumpster's lids hinge at +Z, so its open front is -Z.
    /// The arrow for those two points out of the wall, the same as the dummy's visible front.
    /// </summary>
    private Vector3 FrontDirection =>
        (kind == Kind.FireAlarm || kind == Kind.GarbageBin) ? -transform.forward : transform.forward;

    // Dummies with more than one shape carry one child per shape, and exactly one is shown: the
    // bins as Visual_Small / Visual_Large, the cardboard box as Visual_Random and Visual_1 to 4.
    private void ApplyVariantVisual()
    {
        if (this == null || Application.isPlaying) return;

        if (kind == Kind.GarbageBin)
        {
            ShowOnly(binType == BinType.Large ? "Visual_Large" : "Visual_Small", "Visual_Small", "Visual_Large");
        }
        else if (kind == Kind.CardboardBox)
        {
            string show = boxVariant == BoxVariant.Random ? "Visual_Random" : "Visual_" + (int)boxVariant;
            ShowOnly(show, "Visual_Random", "Visual_1", "Visual_2", "Visual_3", "Visual_4");
        }
    }

    private void ShowOnly(string show, params string[] all)
    {
        foreach (string childName in all)
        {
            Transform child = transform.Find(childName);
            if (child == null) continue;
            bool want = childName == show;
            if (child.gameObject.activeSelf != want) child.gameObject.SetActive(want);
        }
    }

    private static readonly Color[] KindColors =
    {
        new Color(1.00f, 0.40f, 0.75f, 1f), // PlayerSpawn (Pink)
        new Color(1.00f, 0.20f, 0.20f, 1f), // SecurityCamera (Red)
        new Color(0.30f, 0.95f, 0.35f, 1f), // LootSpawn (Green)
        new Color(0.20f, 0.55f, 1.00f, 1f), // ExtractionVan (Blue)
        new Color(0.20f, 0.90f, 0.95f, 1f), // SecurityComputer (Cyan)
        new Color(0.95f, 0.85f, 0.20f, 1f), // DetentionChair (Yellow)
        new Color(1.00f, 0.55f, 0.10f, 1f), // FireAlarm (Orange)
        new Color(0.60f, 0.45f, 0.30f, 1f), // GarbageBin (Brown)
        new Color(0.65f, 0.40f, 0.95f, 1f), // StoreAlarm (Violet)
        new Color(0.80f, 0.60f, 0.35f, 1f), // CardboardBox (Tan)
        new Color(0.80f, 0.60f, 0.35f, 1f), // CardboardPallet (Tan)
        new Color(0.90f, 0.25f, 0.35f, 1f), // VendingMachine (Crimson)
        new Color(0.70f, 0.75f, 0.80f, 1f), // ShoppingCart (Steel)
        new Color(0.45f, 0.60f, 0.75f, 1f), // Trolley (Slate blue)
        new Color(0.70f, 0.75f, 0.80f, 1f), // ShoppingCartSpawner (Steel)
    };

    private void OnDrawGizmos()
    {
        Color c = KindColors[(int)kind];
        Gizmos.color = c;
        Gizmos.DrawSphere(transform.position, 0.12f);
        DrawArrow(transform.position, FrontDirection, 0.6f);

        if (kind == Kind.SecurityCamera)
        {
            Gizmos.color = new Color(c.r, c.g, c.b, 0.18f);
            Matrix4x4 prev = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.DrawFrustum(Vector3.zero, 50f, cameraDetectionRange, 0.1f, 16f / 9f);
            Gizmos.matrix = prev;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Handles.color = Color.white;
        string label = $"GTI {kind}";
        if (kind == Kind.GarbageBin) label += $" ({binType})";
        else if (kind == Kind.CardboardBox) label += $" ({boxVariant})";
        else if (kind == Kind.LootSpawn) label += $" ({LootSizesLabel()})";
        Handles.Label(transform.position + Vector3.up * 0.3f, label, EditorStyles.boldLabel);
    }

    private string LootSizesLabel()
    {
        if ((lootSizes & AllLootSizes) == AllLootSizes || lootSizes == 0) return "Any";
        return lootSizes.ToString();
    }

    private static void DrawArrow(Vector3 origin, Vector3 dir, float len)
    {
        Vector3 tip = origin + dir * len;
        Gizmos.DrawLine(origin, tip);
        Vector3 right = Vector3.Cross(dir, Vector3.up);
        if (right.sqrMagnitude < 0.001f) right = Vector3.Cross(dir, Vector3.forward);
        right.Normalize();
        float h = len * 0.25f;
        Gizmos.DrawLine(tip, tip - dir * h + right * h * 0.5f);
        Gizmos.DrawLine(tip, tip - dir * h - right * h * 0.5f);
    }
#endif
}
