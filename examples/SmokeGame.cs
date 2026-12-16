using Devkit;
using UnityEngine;

// The whole devkit hookup for a tiny "game": a cube that spins, a score, a level name.
public static class SmokeGame
{
    static GameObject cube; static int score; static string level = "none";
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        if (Camera.main == null) { var c = new GameObject("Cam").AddComponent<Camera>(); c.tag = "MainCamera"; c.transform.position = new Vector3(0, 0, -4); }
        Dev.State("score", "current score", () => score);
        Dev.State("level", "loaded level", () => level);
        Dev.Action("add", "add <n>: add to the score", a => { score += int.Parse(a[0]); return score; });
        Dev.BootHandler = b => { level = b.Str("play", level); score = (int)b.Num("score", score); };
        Dev.Tick = dt => cube.transform.Rotate(0, 90 * dt, 0);
    }
}
