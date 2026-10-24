using System;
using UnityEngine;

public enum LevelState
{
    Playing,
    Paused,
    Lost,
}

/// <summary>
/// Gameplay events for presentation (effects, sound). Each is raised after the game state it reports has changed,
/// so listeners only present it and never feed anything back into the game.
/// </summary>
public static class GameEvents
{
    /// <summary>Player bullet left the gun: type, muzzle position, direction.</summary>
    public static event Action<BulletType, Vector2, Vector2> PlayerFired;
    /// <summary>Sniper charge started (the shot follows when the charge ends): position, direction.</summary>
    public static event Action<Vector2, Vector2> SniperCharged;
    public static event Action<Vector3> EnemyFired;
    /// <summary>An enemy took damage; it may already be dead and pooled (inactive).</summary>
    public static event Action<EnemyController> EnemyHit;
    /// <summary>An enemy died at a position, dropping a pool of its colour.</summary>
    public static event Action<Vector3, PlayerColor> EnemyDied;
    public static event Action<PlayerController> PlayerHit;
    /// <summary>Player took on a colour (bullet upgrade); White never raises it.</summary>
    public static event Action<PlayerController, PlayerColor> PlayerPoweredUp;
    /// <summary>Player went back to White from a colour.</summary>
    public static event Action<PlayerController> PlayerPoweredDown;
    public static event Action<LevelState> LevelChanged;
    /// <summary>A grenade exploded: centre and blast radius (enemies inside were already hit).</summary>
    public static event Action<Vector2, float> GrenadeExploded;

    public static void RaisePlayerFired(BulletType type, Vector2 position, Vector2 direction) => PlayerFired?.Invoke(type, position, direction);
    public static void RaiseSniperCharged(Vector2 position, Vector2 direction) => SniperCharged?.Invoke(position, direction);
    public static void RaiseEnemyFired(Vector3 position) => EnemyFired?.Invoke(position);
    public static void RaiseEnemyHit(EnemyController enemy) => EnemyHit?.Invoke(enemy);
    public static void RaiseEnemyDied(Vector3 position, PlayerColor color) => EnemyDied?.Invoke(position, color);
    public static void RaisePlayerHit(PlayerController player) => PlayerHit?.Invoke(player);
    public static void RaisePlayerPoweredUp(PlayerController player, PlayerColor color) => PlayerPoweredUp?.Invoke(player, color);
    public static void RaisePlayerPoweredDown(PlayerController player) => PlayerPoweredDown?.Invoke(player);
    public static void RaiseLevelChanged(LevelState state) => LevelChanged?.Invoke(state);
    public static void RaiseGrenadeExploded(Vector2 centre, float radius) => GrenadeExploded?.Invoke(centre, radius);
}
