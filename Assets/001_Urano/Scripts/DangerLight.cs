using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 敵に見つかるたびに1段階ずつ明るくなり、無事に隠れられたら（そのライトを使う敵が全員巡回に戻ったら）
/// 色と明るさを少しずつ元に戻すライト。
///
/// 色はライトを使う敵全員の状態で決まる：
///   1体でも追跡中 → 追跡色（赤）／ 追跡中はいないが捜索中がいる → 捜索色（紫）／ 全員巡回 → 元の色へ戻る
///
/// EnemyAI の Eye Light に入れたライトに自動で付く（設定を変えたいときは先に手で付けておく）。
/// 1つのライトを複数の敵で共有していても、敵ごとに別のライトでも動く。
/// </summary>
[RequireComponent(typeof(Light))]
public class DangerLight : MonoBehaviour
{
    public enum Mode
    {
        Calm,   // 巡回中
        Search, // 見失って捜索中
        Chase,  // 追跡中
    }

    [Header("明るさ")]
    [Tooltip("何回目の発見まで明るくなるか")]
    [SerializeField, Min(1)] private int maxLevel = 3;
    [Tooltip("1段階ごとに増える明るさ（元の明るさ × この値）。1なら 2倍→3倍→4倍")]
    [SerializeField, Min(0f)] private float intensityPerLevel = 1f;

    [Header("隠れられたあとの戻り方")]
    [Tooltip("全員が巡回に戻ってから、何秒ごとに1段階暗くなるか")]
    [SerializeField, Min(0.1f)] private float calmDownTime = 2f;
    [Tooltip("元の色・明るさへ戻っていく速さ（大きいほど早く戻る。2で約1.5秒）")]
    [SerializeField, Min(0.01f)] private float returnSpeed = 2f;

    [Header("色")]
    [SerializeField] private Color chaseColor = Color.red;
    [SerializeField] private Color searchColor = Color.magenta;

    private Light target;
    private Color baseColor;
    private float baseIntensity;
    private int level;
    private float calmTimer;

    private readonly Dictionary<EnemyAI, Mode> modes = new Dictionary<EnemyAI, Mode>();
    private readonly List<EnemyAI> removeBuffer = new List<EnemyAI>();

    public int Level => level;

    public static DangerLight For(Light light)
    {
        if (light == null) return null;

        if (!light.TryGetComponent(out DangerLight danger))
            danger = light.gameObject.AddComponent<DangerLight>();

        return danger;
    }

    private void Awake()
    {
        target = GetComponent<Light>();
        baseColor = target.color;
        baseIntensity = target.intensity;
    }

    /// <summary>敵に見つかった：1段階明るくする</summary>
    public void OnFound(EnemyAI enemy)
    {
        level = Mathf.Min(level + 1, maxLevel);
        calmTimer = calmDownTime;
        modes[enemy] = Mode.Chase;
        target.intensity = TargetIntensity();
    }

    /// <summary>各敵が毎フレーム今の状態を知らせる</summary>
    public void Report(EnemyAI enemy, Mode mode)
    {
        modes[enemy] = mode;
    }

    private float TargetIntensity()
    {
        return baseIntensity * (1f + intensityPerLevel * level);
    }

    private void Update()
    {
        bool anyChase = false;
        bool anySearch = false;

        removeBuffer.Clear();
        foreach (KeyValuePair<EnemyAI, Mode> pair in modes)
        {
            if (pair.Key == null || !pair.Key.isActiveAndEnabled)
            {
                removeBuffer.Add(pair.Key);
                continue;
            }

            if (pair.Value == Mode.Chase) anyChase = true;
            else if (pair.Value == Mode.Search) anySearch = true;
        }

        foreach (EnemyAI e in removeBuffer)
            modes.Remove(e);

        // 1体でも追われている：赤、明るさは今の段階のまま
        if (anyChase)
        {
            target.color = chaseColor;
            target.intensity = TargetIntensity();
            calmTimer = calmDownTime;
            return;
        }

        // 追跡はいないが探されている：紫、明るさは今の段階のまま
        if (anySearch)
        {
            target.color = searchColor;
            target.intensity = TargetIntensity();
            calmTimer = calmDownTime;
            return;
        }

        // 無事に隠れられた：一定時間ごとに1段階ずつ下げ、色と明るさを元へ戻す
        if (level > 0)
        {
            calmTimer -= Time.deltaTime;
            if (calmTimer <= 0f)
            {
                level--;
                calmTimer = calmDownTime;
            }
        }

        float k = 1f - Mathf.Exp(-returnSpeed * Time.deltaTime);
        target.color = Color.Lerp(target.color, baseColor, k);
        target.intensity = Mathf.Lerp(target.intensity, TargetIntensity(), k);
    }
}
