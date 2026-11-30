using System.Collections;
using UnityEngine;

/// <summary>
/// 非アクティブになるオブジェクトの代わりにコルーチンを回す係。
/// CoroutineRunner.Run(...) で、シーン内に1つだけ自動で作られる（シーンが変われば一緒に消える）。
/// </summary>
public class CoroutineRunner : MonoBehaviour
{
    private static CoroutineRunner instance;

    public static Coroutine Run(IEnumerator routine)
    {
        if (instance == null)
            instance = new GameObject("CoroutineRunner").AddComponent<CoroutineRunner>();

        return instance.StartCoroutine(routine);
    }
}
