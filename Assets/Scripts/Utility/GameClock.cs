using System;
using UnityEngine;

/// The one clock the whole game reads: lighting, his sense of night, needs draining, habits.
/// At speed 1 it simply follows the device's real local time.
/// Put this on an empty GameObject called GameClock.
public class GameClock : MonoBehaviour
{
    public static GameClock Instance { get; private set; }

    [Tooltip("1 = real time. 600 = 10 in-game minutes per real second. This is the ONLY speed setting now.")]
    public float timeScale = 1f;
    [Tooltip("-1 = start at the real time. Otherwise start the game at this hour (0-24), handy for testing dawn or dusk. At speed 1 it then runs on its own clock instead of following the real one.")]
    public float startHour = -1f;

    DateTime gameTime;

    void Awake()
    {
        Instance = this;
        gameTime = startHour >= 0f ? DateTime.Today.AddHours(startHour) : DateTime.Now;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        bool followRealClock = startHour < 0f && Mathf.Approximately(timeScale, 1f);
        if (followRealClock) gameTime = DateTime.Now;
        else gameTime = gameTime.AddSeconds(Time.deltaTime * timeScale);
    }

    // Static accessors. If no GameClock is in the scene they fall back to the real clock at normal speed.
    public static float Scale => Instance != null ? Instance.timeScale : 1f;
    static DateTime Now => Instance != null ? Instance.gameTime : DateTime.Now;

    /// 0 to 24, e.g. 14.5 = 2:30pm.
    public static float Hour => (float)Now.TimeOfDay.TotalHours;
    public static int HourInt => Now.Hour;
    public static bool IsNight => HourInt >= 20 || HourInt < 6;
    public static string TimeString => Now.ToString("HH:mm");
}