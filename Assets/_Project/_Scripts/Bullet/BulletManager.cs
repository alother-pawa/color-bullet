using System;
using UnityEngine;

public class BulletManager : MonoBehaviour
{
    [SerializeField] private BulletPool_Default poolDefault;
    [SerializeField] private BulletPool_Shotgun poolShotgun;
    [SerializeField] private BulletPool_Sniper poolSniper;
    [SerializeField] private BulletPool_Grenade poolGrenade;
    
    private CountdownTimer _defaultFireRateTimer;
    private CountdownTimer _shotgunFireRateTimer;
    private CountdownTimer _sniperFireRateTimer;
    private CountdownTimer _grenadeFireRateTimer;

    [SerializeField] private BulletType _currentBulletType = BulletType.Default;
    private CountdownTimer _defaultTimer;
    
    [SerializeField] private bool _canFire = true;

    public BulletType CurrentBulletType => _currentBulletType;
    public bool CanFire => _canFire;

    /// <summary>
    /// Reload of the gun: 1 when it can fire, otherwise the progress of the fire-rate wait after the last shot.
    /// 0 while a sniper shot is still charging (no wait has started yet).
    /// </summary>
    public float ReloadProgress
    {
        get
        {
            if (_canFire) return 1f;
            if (_defaultFireRateTimer is { IsRunning: true }) return _defaultFireRateTimer.Process();
            if (_shotgunFireRateTimer is { IsRunning: true }) return _shotgunFireRateTimer.Process();
            if (_sniperFireRateTimer is { IsRunning: true }) return _sniperFireRateTimer.Process();
            if (_grenadeFireRateTimer is { IsRunning: true }) return _grenadeFireRateTimer.Process();
            return 0f;
        }
    }

    private Vector2 _chargePosition;
    private Vector2 _chargeDirection;

    private void Start()
    {
        _defaultFireRateTimer = new CountdownTimer(poolDefault.Info.fireRate);
        _defaultFireRateTimer.OnTimerStop += () => _canFire = true;
        
        _shotgunFireRateTimer = new CountdownTimer(poolShotgun.Info.fireRate);
        _shotgunFireRateTimer.OnTimerStop += () => _canFire = true;
        
        _sniperFireRateTimer = new CountdownTimer(poolSniper.Info.fireRate);
        _sniperFireRateTimer.OnTimerStop += () => _canFire = true;

        _grenadeFireRateTimer = new CountdownTimer(poolGrenade.Info.fireRate);
        _grenadeFireRateTimer.OnTimerStop += () => _canFire = true;
    }

    private void Update()
    {
        _defaultFireRateTimer.Tick(Time.deltaTime);
        _shotgunFireRateTimer.Tick(Time.deltaTime);
        _sniperFireRateTimer.Tick(Time.deltaTime);
        _grenadeFireRateTimer.Tick(Time.deltaTime);
    }
    
    public void FireDefault(Vector2 position, Vector2 direction)
    {
        _canFire = false;
        _defaultFireRateTimer.Start();
        
        var bullet = poolDefault.Get();
        bullet.OnFire(position, direction);
        GameEvents.RaisePlayerFired(BulletType.Default, position, direction);
    }
    
    public void FireShotgun(Vector2 position, Vector2 direction)
    {
        _canFire = false;
        _shotgunFireRateTimer.Start();
        
        var bullet = poolShotgun.Get();
        bullet.OnFire(position, direction);
        GameEvents.RaisePlayerFired(BulletType.Shotgun, position, direction);
    }

    public void ChargeSniper(Vector2 position, Vector2 direction)
    {
        _canFire = false;
        
        _chargePosition = position;
        _chargeDirection = direction;
        GameEvents.RaiseSniperCharged(position, direction);
    }
    
    public void FireSniper()
    {
        _sniperFireRateTimer.Start();
        
        var bullet = poolSniper.Get();
        bullet.OnFire(_chargePosition, _chargeDirection);
        GameEvents.RaisePlayerFired(BulletType.Sniper, _chargePosition, _chargeDirection);
    }

    /// <summary>Lobs a grenade from a position to an aimed point (it lands there, within its range).</summary>
    public void FireGrenade(Vector2 position, Vector2 aim)
    {
        _canFire = false;
        _grenadeFireRateTimer.Start();

        var bullet = poolGrenade.Get();
        bullet.Launch(position, aim);
        GameEvents.RaisePlayerFired(BulletType.Grenade, position, (aim - position).normalized);
    }

    public void ChangeBulletType(BulletType type)
    {
        _currentBulletType = type;
    }
    
    public void ResetAllPool()
    {
        poolDefault.ResetPool();
        poolShotgun.ResetPool();
        poolSniper.ResetPool();
        poolGrenade.ResetPool();
    }
}

public enum BulletType
{
    Default,
    Shotgun,
    Sniper,
    Grenade,
}
