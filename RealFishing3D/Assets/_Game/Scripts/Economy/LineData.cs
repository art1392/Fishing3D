using UnityEngine;

/// <summary>
/// Леска (data-only ScriptableObject) — отдельный предмет снаряжения (как в RF4: удочка,
/// катушка, леска раздельно). Задаёт прочность на разрыв (кг). Эффективная прочность в бою =
/// min(прочность лески, макс.леска удилища) — лёгкое удилище не «тянет» толстую леску.
/// </summary>
[CreateAssetMenu(menuName = "Fishing/Line Data")]
public class LineData : ScriptableObject
{
    [Header("Идентичность")]
    public string lineName = "Леска";
    [Tooltip("Толщина для подписи (мм), косметика.")]
    public float diameterMm = 0.15f;

    [Header("Характеристика")]
    [Tooltip("Прочность на разрыв, кг. Натяжение = тяга рыбы / прочность; ≥1 при подмотке → обрыв.")]
    public float strengthKg = 2f;

    [Header("Экономика")]
    [Tooltip("Цена в магазине. 0 — стартовая леска (есть с начала).")]
    public int price = 0;

    [Header("Визуал (опционально)")]
    [Tooltip("Цвет лески (на будущее — тинт LineRenderer).")]
    public Color tint = new Color(0.75f, 0.75f, 0.82f, 0.85f);
}
