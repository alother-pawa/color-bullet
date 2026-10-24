using UnityEngine;

/// <summary>
/// Grenade launcher shot (red): flies until it touches an enemy or its flight time (Info.duration) runs out, then
/// explodes. The blast damages every enemy within the radius and pushes each one away from the centre; the bullet
/// stays in place for its "Explode" animation and then despawns.
/// </summary>
public class Bullet_Grenade : PlayerBullet
{
    [SerializeField] private float _blastRadius = 1.75f;
    [SerializeField] private float _blastDuration = 0.42f;

    private CountdownTimer _blastTimer;
    private bool _exploded;

    public float BlastRadius => _blastRadius;

    protected override void Awake()
    {
        base.Awake();
        _blastTimer = new CountdownTimer(_blastDuration);
        _blastTimer.OnTimerStop += Despawn;
    }

    public override void OnFire(Vector2 position, Vector2 flyDirection)
    {
        _exploded = false;
        _blastTimer.Pause();
        base.OnFire(position, flyDirection);
    }

    private void LateUpdate() => _blastTimer.Tick(Time.deltaTime);

    protected override void Flying()
    {
        if (!_exploded) base.Flying();
    }

    protected override void OnLifetimeEnd() => Explode();

    protected override void OnTriggerEnter2D(Collider2D collision)
    {
        if (_exploded || collision.CompareTag("Player")) return;
        if (!collision.TryGetComponent(out EnemyDamageReceiver _)) return;
        Explode();
    }

    private void Explode()
    {
        if (_exploded) return;
        _exploded = true;

        Vector2 centre = transform.position;
        foreach (var hit in Physics2D.OverlapCircleAll(centre, _blastRadius))
        {
            if (!hit.TryGetComponent(out EnemyDamageReceiver receiver)) continue;
            var push = (Vector2)hit.transform.position - centre;
            if (push == Vector2.zero) push = direction;
            dmgDealer.DealOneShotDamage(Info.damage, receiver, push.normalized);
        }

        Animator.transform.rotation = Quaternion.identity;
        Animator.CrossFade("Explode", 0);
        _blastTimer.Start();
        GameEvents.RaiseGrenadeExploded(centre, _blastRadius);
    }
}
