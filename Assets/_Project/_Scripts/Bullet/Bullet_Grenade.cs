using UnityEngine;

/// <summary>
/// Grenade launcher shot (red): lobbed in an arc to the aimed point (at most MaxRange away) and explodes where it
/// lands. It flies over enemies; only the blast hurts. The blast damages every enemy within the radius and pushes
/// each one away from the centre; the bullet stays in place for its "Explode" animation and then despawns.
/// A red reticle marks the landing point for the whole flight.
/// </summary>
public class Bullet_Grenade : PlayerBullet
{
    private const int MarkerOrder = -2; // on the floor, under the characters

    [SerializeField] private float _blastRadius = 1.75f;
    [SerializeField] private float _blastDuration = 0.42f;
    [SerializeField] private float _minFlightTime = 0.3f;
    [SerializeField] private float _arcHeightPerUnit = 0.2f;
    [SerializeField] private float _maxArcHeight = 1.5f;

    private CountdownTimer _blastTimer;
    private SpriteRenderer _marker;
    private bool _exploded;
    private Vector2 _from;
    private Vector2 _target;
    private float _flightTime;
    private float _elapsed;
    private float _arcHeight;

    public float BlastRadius => _blastRadius;

    /// <summary>
    /// Farthest landing point: the bullet's speed over its lifetime (Info.duration), less a margin so the landing
    /// always comes before the lifetime fallback.
    /// </summary>
    public float MaxRange => Info.flySpeed * (Info.duration - 0.05f);

    protected override void Awake()
    {
        base.Awake();
        _blastTimer = new CountdownTimer(_blastDuration);
        _blastTimer.OnTimerStop += Despawn;
        _marker = PixelArt.Part(transform, "Target", PixelArt.Ring, MarkerOrder);
        _marker.enabled = false;
    }

    /// <summary>Lobs the grenade from a position towards an aimed point (clamped to MaxRange).</summary>
    public void Launch(Vector2 position, Vector2 aim)
    {
        var offset = Vector2.ClampMagnitude(aim - position, MaxRange);
        if (offset == Vector2.zero) offset = Vector2.right * 0.01f;
        _target = position + offset;
        float distance = offset.magnitude;
        _flightTime = Mathf.Max(_minFlightTime, distance / Info.flySpeed);
        _arcHeight = Mathf.Min(_maxArcHeight, distance * _arcHeightPerUnit);
        _elapsed = 0f;
        _exploded = false;
        _blastTimer.Pause();
        OnFire(position, offset.normalized);
        _from = transform.position;
    }

    private void LateUpdate()
    {
        _blastTimer.Tick(Time.deltaTime);

        bool inFlight = !_exploded && gameObject.activeInHierarchy;
        _marker.enabled = inFlight;
        if (!inFlight) return;
        // The marker sits on the landing point while the grenade travels; it shrinks as the grenade comes down.
        float t = Mathf.Clamp01(_elapsed / _flightTime);
        _marker.transform.position = _target;
        // The ring sprite is 1.5 units across at scale 1; it closes in on the blast's size as the grenade lands.
        _marker.transform.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, t) * (_blastRadius * 2f / 1.5f);
        _marker.color = new Color(0.93f, 0.27f, 0.27f, Mathf.Lerp(0.5f, 0.9f, t));
    }

    protected override void Flying()
    {
        if (_exploded) return;
        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / _flightTime);
        transform.position = Vector2.Lerp(_from, _target, t);
        // Height above the ground drawn on the model: a parabola peaking mid-flight, a bit bigger at the top.
        float height = 4f * _arcHeight * t * (1f - t);
        Animator.transform.localPosition = new Vector3(0f, height, 0f);
        Animator.transform.localScale = Vector3.one * (1f + 0.35f * height / Mathf.Max(_maxArcHeight, 0.01f));
        if (t >= 1f) Explode();
    }

    // The flight ends at the target; the bullet's lifetime is only a fallback.
    protected override void OnLifetimeEnd() => Explode();

    // A lobbed grenade flies over enemies.
    protected override void OnTriggerEnter2D(Collider2D collision)
    {
    }

    private void Explode()
    {
        if (_exploded) return;
        _exploded = true;
        _marker.enabled = false;

        Vector2 centre = transform.position;
        foreach (var hit in Physics2D.OverlapCircleAll(centre, _blastRadius))
        {
            if (!hit.TryGetComponent(out EnemyDamageReceiver receiver)) continue;
            var push = (Vector2)hit.transform.position - centre;
            if (push == Vector2.zero) push = direction;
            dmgDealer.DealOneShotDamage(Info.damage, receiver, push.normalized);
        }

        Animator.transform.localPosition = Vector3.zero;
        Animator.transform.localScale = Vector3.one;
        Animator.transform.rotation = Quaternion.identity;
        Animator.CrossFade("Explode", 0);
        _blastTimer.Start();
        GameEvents.RaiseGrenadeExploded(centre, _blastRadius);
    }
}
