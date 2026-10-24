using UnityEngine;

/// <summary>
/// An enemy's health above it, drawn from its DamageReceiver every frame (not an effect: shown the same with effects
/// on or off). Hidden at full health; once hurt, the bar shrinks and turns from green to yellow to red. At a third of
/// its health or less the enemy is one good hit from death: the bar is red and, with effects on, blinks.
/// Keeps its left-to-right reading when the enemy flips to face the player.
/// </summary>
[RequireComponent(typeof(DamageReceiver))]
public class EnemyHealthBar : MonoBehaviour
{
    private const int Order = 19; // above characters and effects, under the player's weapon indicator
    private const float Width = 0.9f;
    private const float Height = 2f / PixelArt.PixelsPerUnit;
    private const float Offset = 0.6f;
    private const float LowFraction = 1f / 3f;
    private const float BlinkHz = 6f;
    private static readonly Color Back = new Color(0.1f, 0.08f, 0.12f, 0.85f);
    private static readonly Color High = new Color(0.45f, 0.85f, 0.35f);
    private static readonly Color Mid = new Color(0.95f, 0.8f, 0.25f);
    private static readonly Color Low = new Color(0.95f, 0.25f, 0.25f);

    private DamageReceiver _health;
    private Transform _bar;
    private SpriteRenderer _back, _fill;

    private void Awake()
    {
        _health = GetComponent<DamageReceiver>();
        _bar = new GameObject("HealthBar").transform;
        _bar.SetParent(transform, false);
        _bar.localPosition = new Vector3(0f, Offset, 0f);
        _back = PixelArt.Part(_bar, "Back", PixelArt.Pixel, Order);
        _fill = PixelArt.Part(_bar, "Fill", PixelArt.Pixel, Order + 1);
        _back.color = Back;
        PixelArt.Fill(_back, Vector2.zero, Width, Height, 1f);
    }

    private void LateUpdate()
    {
        float max = _health.MaxHP;
        float hp = _health.CurrentHP;
        bool show = max > 0f && hp > 0f && hp < max;
        _back.enabled = _fill.enabled = show;
        if (!show) return;

        // Undo the enemy's facing flip so the bar always empties towards the left.
        _bar.localScale = new Vector3(Mathf.Sign(transform.localScale.x), 1f, 1f);

        float fraction = hp / max;
        bool low = fraction <= LowFraction;
        PixelArt.Fill(_fill, Vector2.zero, Width, Height, fraction);
        _fill.color = low ? Low : fraction <= 2f * LowFraction ? Mid : High;
        if (low && Feel.Enabled && Mathf.Repeat(Time.time * BlinkHz, 1f) < 0.5f) _fill.color = Color.white;
    }
}
