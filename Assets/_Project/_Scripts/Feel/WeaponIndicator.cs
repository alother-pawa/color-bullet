using UnityEngine;

/// <summary>
/// Shows the gun's state at the player, drawn from game state every frame (not an effect: it ignores Feel.Enabled
/// and shows the same with effects on or off):
/// - a reload bar under the player, in the gun's colour, filling while the gun waits after a shot; hidden when it
///   can fire;
/// - a ring closing in on the player while a sniper shot charges; it reaches the player as the shot fires.
/// With effects on, a reload that completes blinks the full bar pale yellow for a moment before it hides.
/// Follows the player without rotating with it.
/// </summary>
public class WeaponIndicator : MonoBehaviour
{
    private const int PixelsPerUnit = 16;
    private const int Order = 20; // above characters and effects
    private const float BarWidth = 1f;
    private const float BarHeight = 2f / PixelsPerUnit;
    private const float BarOffset = -0.75f;
    private const float RingFrom = 2.2f;
    private const float RingTo = 0.6f;
    private const float ReadyBlinkSeconds = 0.12f;
    private static readonly Color BarBack = new Color(0.1f, 0.08f, 0.12f, 0.85f);
    private static readonly Color ReadyColor = new Color(1f, 0.95f, 0.6f);

    private PlayerController _player;
    private BulletManager _gun;
    private SpriteRenderer _back, _fill, _ring;
    private float _lastProgress = 1f;
    private float _readyBlink;

    public static WeaponIndicator Create(PlayerController player, BulletManager gun, Sprite pixel, Sprite ring)
    {
        var indicator = new GameObject("WeaponIndicator").AddComponent<WeaponIndicator>();
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(indicator.gameObject, player.gameObject.scene);
        indicator._player = player;
        indicator._gun = gun;
        indicator._back = indicator.Part("Back", pixel, Order);
        indicator._fill = indicator.Part("Fill", pixel, Order + 1);
        indicator._ring = indicator.Part("Ring", ring, Order);
        indicator._back.transform.localScale = new Vector3(BarWidth, BarHeight, 1f) * PixelsPerUnit;
        indicator._back.color = BarBack;
        indicator.LateUpdate();
        return indicator;
    }

    private SpriteRenderer Part(string name, Sprite sprite, int order)
    {
        var part = new GameObject(name).AddComponent<SpriteRenderer>();
        part.transform.SetParent(transform, false);
        part.sprite = sprite;
        part.sortingOrder = order;
        return part;
    }

    private void LateUpdate()
    {
        if (_player == null || _gun == null) return;
        transform.position = _player.transform.position;
        bool alive = _player.gameObject.activeInHierarchy;

        // Sniper charge ring
        bool charging = alive && _player.IsCharging;
        _ring.enabled = charging;
        if (charging)
        {
            float t = Mathf.Clamp01(_player.ChargeProgress);
            _ring.transform.localScale = Vector3.one * Mathf.Lerp(RingFrom, RingTo, t);
            var c = FeelDirector.Tint(PlayerColor.Purple);
            c.a = Mathf.Lerp(0.5f, 1f, t);
            _ring.color = c;
        }

        // Reload bar
        float progress = _gun.ReloadProgress;
        if (_lastProgress < 1f && progress >= 1f && Feel.Enabled) _readyBlink = ReadyBlinkSeconds;
        _lastProgress = progress;
        if (_readyBlink > 0f) _readyBlink -= Time.deltaTime;

        bool reloading = progress < 1f && !charging;
        bool blinking = _readyBlink > 0f && Feel.Enabled;
        bool showBar = alive && (reloading || blinking);
        _back.enabled = _fill.enabled = showBar;
        if (!showBar) return;

        float fill = blinking ? 1f : Mathf.Clamp01(progress);
        _back.transform.localPosition = new Vector3(0f, BarOffset, 0f);
        _fill.transform.localScale = new Vector3(BarWidth * fill, BarHeight, 1f) * PixelsPerUnit;
        _fill.transform.localPosition = new Vector3((fill - 1f) * BarWidth / 2f, BarOffset, 0f);
        _fill.color = blinking ? ReadyColor : FeelDirector.Tint(_player.CurrentColor);
    }
}
