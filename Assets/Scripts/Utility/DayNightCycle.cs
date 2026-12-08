using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Put this on a Global Light 2D. Tints the world using the shared GameClock.
[RequireComponent(typeof(Light2D))]
public class DayNightCycle : MonoBehaviour
{
    // Hour of day -> light color. Edit these to change the look. Last entry must match the first.
    static readonly float[] Hours =
        { 0f, 5f, 6.5f, 8f, 17f, 19f, 20.5f, 24f };
    static readonly Color[] Colors =
    {
        new Color(0.20f, 0.23f, 0.40f),   // midnight
        new Color(0.25f, 0.28f, 0.45f),   // pre-dawn
        new Color(1.00f, 0.72f, 0.52f),   // sunrise
        new Color(1.00f, 1.00f, 1.00f),   // morning
        new Color(1.00f, 0.98f, 0.92f),   // late afternoon
        new Color(1.00f, 0.55f, 0.35f),   // sunset
        new Color(0.30f, 0.32f, 0.50f),   // dusk
        new Color(0.20f, 0.23f, 0.40f),   // midnight again
    };

    Light2D sun;

    void Awake() => sun = GetComponent<Light2D>();

    void Update() => sun.color = ColorAt(GameClock.Hour);

    static Color ColorAt(float hour)
    {
        for (int i = 0; i < Hours.Length - 1; i++)
        {
            if (hour <= Hours[i + 1])
            {
                float t = Mathf.InverseLerp(Hours[i], Hours[i + 1], hour);
                return Color.Lerp(Colors[i], Colors[i + 1], t);
            }
        }
        return Colors[Colors.Length - 1];
    }
}