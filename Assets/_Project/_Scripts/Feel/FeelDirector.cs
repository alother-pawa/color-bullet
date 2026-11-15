using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Presents gameplay events as effects: muzzle flashes, an impact and a squash on the enemy hit, a blast in the
/// enemy's colour when it dies, a grenade blast, a crackle and red flash on the player when hit, a ring
/// when the player takes on a colour, sparks, camera shake, and HUD punches (score on a kill, health bar on a hit).
/// Frame animations come from Resources/Fx (BDragon1727's effect pack, cut by Tools/ArtGen/build_fx.py).
/// Holds no game state: each effect starts from the state the game already reached, and with Feel.Enabled off it is
/// skipped. Effects run on scaled time, so they freeze with the game on pause and game over; leaving play (retry,
/// game over, scene change) completes them so nothing lingers.
/// Lives for the whole session next to SoundDirector and binds to each scene as it loads, adding the button and
/// panel feel to its UI, the player's WeaponIndicator and the enemies' EnemyHealthBar (both shown in both modes).
/// </summary>
public class FeelDirector : MonoBehaviour
{
    private static readonly string[] PanelNames = { "MainMenu", "BulletMenu", "PausePanel", "RetryPanel" };

    // Sorting (Default layer; the HUD canvas is on the UI layer above): floor -10, colour pools -1, characters and
    // bullets 0. Rings lie on the floor under the characters; sparks fly over them.
    private const int RingOrder = -2;
    private const int SparkOrder = 5;

    private static readonly Color HitFlash = new Color(1f, 0.35f, 0.35f);

    private Scene _boundScene;
    private LevelState _level = LevelState.Playing;

    private Transform _playerModel;
    private Vector3 _playerModelScale;
    private SpriteRenderer _playerSprite;
    private Transform _score;
    private Transform _healthBar;

    private float _shakeTime;
    private float _shakeDuration;
    private float _shakeStrength;

    private readonly List<SpriteRenderer> _sprites = new List<SpriteRenderer>();
    private readonly Dictionary<string, Sprite[]> _frames = new Dictionary<string, Sprite[]>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        var root = new GameObject("----Feel----");
        DontDestroyOnLoad(root);
        root.AddComponent<FeelDirector>();
        root.AddComponent<SoundDirector>();
    }

    /// <summary>The colour an effect takes for a player/enemy colour.</summary>
    public static Color Tint(PlayerColor color) => color switch
    {
        PlayerColor.Orange => new Color(0.98f, 0.55f, 0.2f),
        PlayerColor.Purple => new Color(0.7f, 0.42f, 0.95f),
        PlayerColor.Red => new Color(0.93f, 0.27f, 0.27f),
        _ => Color.white,
    };

    private void Awake()
    {
        // A kill runs about 40 tweens (16 sparks and a ring); room for many overlapping without DOTween resizing.
        DOTween.SetTweensCapacity(800, 200);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated);
        GameEvents.PlayerFired += OnPlayerFired;
        GameEvents.EnemyFired += OnEnemyFired;
        GameEvents.EnemyHit += OnEnemyHit;
        GameEvents.EnemyDied += OnEnemyDied;
        GameEvents.PlayerHit += OnPlayerHit;
        GameEvents.PlayerPoweredUp += OnPlayerPoweredUp;
        GameEvents.PlayerPoweredDown += OnPlayerPoweredDown;
        GameEvents.LevelChanged += OnLevelChanged;
        GameEvents.GrenadeExploded += OnGrenadeExploded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated);
        GameEvents.PlayerFired -= OnPlayerFired;
        GameEvents.EnemyFired -= OnEnemyFired;
        GameEvents.EnemyHit -= OnEnemyHit;
        GameEvents.EnemyDied -= OnEnemyDied;
        GameEvents.PlayerHit -= OnPlayerHit;
        GameEvents.PlayerPoweredUp -= OnPlayerPoweredUp;
        GameEvents.PlayerPoweredDown -= OnPlayerPoweredDown;
        GameEvents.LevelChanged -= OnLevelChanged;
        GameEvents.GrenadeExploded -= OnGrenadeExploded;
    }

    private void Start() => Bind(SceneManager.GetActiveScene());

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Bind(scene);

    /// <summary>Finds what the effects touch in a newly loaded scene and adds the UI feel. Once per scene.</summary>
    private void Bind(Scene scene)
    {
        if (scene == _boundScene) return;
        _boundScene = scene;
        EndEffects();
        _level = LevelState.Playing;

        _playerModel = null;
        _playerSprite = null;
        _score = null;
        _healthBar = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            var player = root.GetComponentInChildren<PlayerController>(true);
            if (player != null && _playerSprite == null)
            {
                var gun = scene.GetRootGameObjects()
                    .Select(r => r.GetComponentInChildren<BulletManager>(true)).FirstOrDefault(g => g != null);
                if (gun != null) WeaponIndicator.Create(player, gun);
                _playerSprite = player.GetComponentInChildren<SpriteRenderer>(true);
                _playerModel = _playerSprite != null ? _playerSprite.transform : null;
                if (_playerModel != null) _playerModelScale = _playerModel.localScale;
            }

            var score = root.GetComponentInChildren<Text_Score>(true);
            if (score != null) _score = score.transform;
            var health = root.GetComponentInChildren<HealthBar>(true);
            if (health != null) _healthBar = health.transform;

            // Every enemy (the pool's template and any clone already made) shows its health once hurt.
            foreach (var enemy in root.GetComponentsInChildren<EnemyController>(true))
                if (enemy.GetComponent<EnemyHealthBar>() == null) enemy.gameObject.AddComponent<EnemyHealthBar>();

            foreach (var button in root.GetComponentsInChildren<Button>(true))
                if (button.GetComponent<ButtonFeel>() == null) button.gameObject.AddComponent<ButtonFeel>();

            foreach (var rect in root.GetComponentsInChildren<RectTransform>(true))
                if (System.Array.IndexOf(PanelNames, rect.name) >= 0 && rect.GetComponent<PanelFeel>() == null)
                    rect.gameObject.AddComponent<PanelFeel>();
        }
    }

    private void Update()
    {
        if (_shakeTime > 0f) _shakeTime -= Time.deltaTime;
    }

    /// <summary>Offsets the camera after Cinemachine placed it this frame; the next frame starts from its place again.</summary>
    private void OnCameraUpdated(CinemachineBrain brain)
    {
        if (_shakeTime <= 0f || !Feel.Enabled) return;
        float fade = _shakeTime / _shakeDuration;
        brain.transform.position += (Vector3)(Random.insideUnitCircle * (_shakeStrength * fade));
    }

    private void OnLevelChanged(LevelState state)
    {
        var previous = _level;
        _level = state;
        // Pause keeps effects frozen where they are (resume carries on), but the camera must not stay knocked off
        // its place. Game over and a retry end them.
        if (state == LevelState.Paused) _shakeTime = 0f;
        else if (!(state == LevelState.Playing && previous == LevelState.Paused)) EndEffects();
    }

    private bool Live => Feel.Enabled && _level == LevelState.Playing;

    private void OnPlayerFired(BulletType type, Vector2 position, Vector2 direction)
    {
        if (!Live) return;
        var muzzle = (Vector3)(position + direction.normalized * 0.6f);
        switch (type)
        {
            case BulletType.Default:
                Animate("muzzle-white", muzzle, 0.5f, 0.12f);
                Sparks(muzzle, direction, 3, 0.5f, 50f, Color.white);
                break;
            case BulletType.Shotgun:
                Animate("muzzle-orange", muzzle, 0.9f, 0.15f);
                Sparks(muzzle, direction, 12, 1.2f, 40f, Tint(PlayerColor.Orange));
                Shake(0.12f, 0.15f);
                Punch(_playerModel, _playerModelScale, 0.25f);
                break;
            case BulletType.Sniper:
                Animate("muzzle-purple", muzzle, 0.9f, 0.15f);
                Tracer(muzzle, direction, Tint(PlayerColor.Purple));
                Sparks(muzzle, direction, 8, 1.6f, 12f, Tint(PlayerColor.Purple));
                Shake(0.18f, 0.2f);
                Punch(_playerModel, _playerModelScale, 0.3f);
                break;
            case BulletType.Grenade:
                Animate("muzzle-red", muzzle, 0.8f, 0.15f);
                Sparks(muzzle, direction, 5, 0.8f, 30f, Tint(PlayerColor.Red));
                Punch(_playerModel, _playerModelScale, 0.2f);
                break;
        }
    }

    private void OnGrenadeExploded(Vector2 centre, float radius)
    {
        if (!Live) return;
        // The blast frame (32 px at 16 px per unit) is 2 units across; scaled by the radius it covers the blast.
        Animate("death-red", centre, radius, 0.4f);
        Sparks(centre, Vector2.zero, 14, radius, 180f, Tint(PlayerColor.Red));
        Shake(0.2f, 0.25f);
    }

    private void OnEnemyFired(Vector3 position)
    {
        if (!Live) return;
        Sparks(position, Vector2.zero, 3, 0.35f, 180f, new Color(1f, 0.85f, 0.6f));
    }

    private void OnEnemyHit(EnemyController enemy)
    {
        if (!Live || enemy == null) return;
        Animate("hit-" + Key(enemy.EnemyColor), enemy.transform.position, 0.8f, 0.25f);
        Sparks(enemy.transform.position, Vector2.zero, 4, 0.6f, 180f, Tint(enemy.EnemyColor));
        if (!enemy.gameObject.activeInHierarchy) return; // died of this hit: the death burst takes over

        var model = enemy.GetComponentInChildren<SpriteRenderer>();
        if (model == null) return;
        Flash(model, HitFlash);
        Punch(model.transform, Vector3.one, 0.3f);
    }

    private void OnEnemyDied(Vector3 position, PlayerColor color)
    {
        if (!Live) return;
        var tint = Tint(color);
        Animate("death-" + Key(color), position, 1.3f, 0.4f);
        Sparks(position, Vector2.zero, 10, 1.3f, 180f, tint);
        Shake(0.08f, 0.12f);
        if (_score != null) Punch(_score, Vector3.one, 0.3f);
    }

    private void OnPlayerHit(PlayerController player)
    {
        if (!Live) return;
        Animate("player-hit", player.transform.position, 1f, 0.3f);
        Sparks(player.transform.position, Vector2.zero, 6, 0.8f, 180f, HitFlash);
        Shake(0.25f, 0.3f);
        if (_playerSprite != null) Flash(_playerSprite, HitFlash);
        if (_healthBar != null) Punch(_healthBar, Vector3.one, 0.15f);
    }

    private void OnPlayerPoweredUp(PlayerController player, PlayerColor color)
    {
        if (!Live) return;
        Animate("power-" + Key(color), player.transform.position, 1.5f, 0.45f);
        Punch(_playerModel, _playerModelScale, 0.4f);
    }

    private void OnPlayerPoweredDown(PlayerController player)
    {
        if (!Live) return;
        Ring(player.transform.position, Color.white, 1.6f, 0.3f, 0.3f, Ease.InQuad, fadeOut: true);
    }

    // ---------------------------------------------------------------- effect building blocks

    private static string Key(PlayerColor color) => color.ToString().ToLowerInvariant();

    /// <summary>
    /// Plays a frame animation from Resources/Fx (a strip of square frames) once at a point; a missing strip is
    /// skipped. Frames are shown evenly over the duration.
    /// </summary>
    private void Animate(string name, Vector3 point, float scale, float duration)
    {
        var frames = Frames(name);
        if (frames == null) return;
        var renderer = TakeSprite(frames[0], Color.white, SparkOrder);
        renderer.transform.position = point;
        renderer.transform.localScale = Vector3.one * scale;
        DOTween.To(() => 0f, t => renderer.sprite = frames[Mathf.Min(frames.Length - 1, (int)(t * frames.Length))],
                1f, duration)
            .SetEase(Ease.Linear).SetId(Feel.TweenId)
            .OnComplete(() => Release(renderer));
    }

    private Sprite[] Frames(string name)
    {
        if (_frames.TryGetValue(name, out var frames)) return frames;
        var texture = Resources.Load<Texture2D>("Fx/" + name);
        if (texture != null)
        {
            int size = texture.height;
            frames = new Sprite[texture.width / size];
            for (int i = 0; i < frames.Length; i++)
                frames[i] = Sprite.Create(texture, new Rect(i * size, 0, size, size), new Vector2(0.5f, 0.5f), PixelArt.PixelsPerUnit);
        }
        _frames[name] = frames;
        return frames;
    }

    /// <summary>Dots thrown out of a point: along a direction within +-spread degrees, or all around if none.</summary>
    private void Sparks(Vector3 point, Vector2 direction, int count, float reach, float spread, Color color)
    {
        float baseAngle = direction == Vector2.zero ? 0f : Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            var spark = TakeSprite(PixelArt.Dot, color, SparkOrder);
            spark.transform.position = point;
            float angle = (baseAngle + Random.Range(-spread, spread)) * Mathf.Deg2Rad;
            var target = point + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * (reach * Random.Range(0.5f, 1f));
            float duration = Random.Range(0.2f, 0.35f);
            DOTween.Sequence().SetId(Feel.TweenId)
                .Join(spark.transform.DOMove(target, duration).SetEase(Ease.OutCubic))
                .Join(spark.transform.DOScale(0.3f, duration).SetEase(Ease.InQuad))
                .Insert(duration * 0.5f, spark.DOFade(0f, duration * 0.5f))
                .OnComplete(() => Release(spark));
        }
    }

    /// <summary>
    /// A shot's path drawn as a long line from the muzzle that thins and fades out: the sniper round itself is too fast
    /// to read, the line shows where it went (it pierces, so the whole path).
    /// </summary>
    private void Tracer(Vector3 from, Vector2 direction, Color color)
    {
        const float length = 16f, width = 3f / PixelArt.PixelsPerUnit, duration = 0.22f;
        var dir = direction.normalized;
        var line = TakeSprite(PixelArt.Pixel, color, SparkOrder);
        line.transform.position = from + (Vector3)(dir * (length / 2f));
        line.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        line.transform.localScale = new Vector3(length, width, 1f) * PixelArt.PixelsPerUnit;
        DOTween.Sequence().SetId(Feel.TweenId)
            .Join(line.transform.DOScaleY(0f, duration).SetEase(Ease.InQuad))
            .Join(line.DOFade(0f, duration).SetEase(Ease.InQuad))
            .OnComplete(() => Release(line));
    }

    private void Ring(Vector3 point, Color color, float from, float to, float duration, Ease ease, bool fadeOut)
    {
        var ring = TakeSprite(PixelArt.Ring, color, RingOrder);
        ring.transform.position = point;
        ring.transform.localScale = Vector3.one * from;
        var sequence = DOTween.Sequence().SetId(Feel.TweenId)
            .Join(ring.transform.DOScale(to, duration).SetEase(ease))
            .OnComplete(() => Release(ring));
        if (fadeOut) sequence.Join(ring.DOFade(0f, duration).SetEase(Ease.InQuad));
    }

    private static void Flash(SpriteRenderer sprite, Color color)
    {
        // Characters are drawn untinted; the flash always returns to white.
        sprite.DOKill(true);
        sprite.color = color;
        sprite.DOColor(Color.white, 0.15f).SetId(Feel.TweenId).OnKill(() => sprite.color = Color.white);
    }

    private static void Punch(Transform target, Vector3 rest, float strength)
    {
        if (target == null) return;
        target.DOKill(true);
        target.localScale = rest;
        target.DOPunchScale(rest * strength, 0.2f, 6, 0.5f).SetId(Feel.TweenId)
            .OnKill(() => target.localScale = rest);
    }

    private void Shake(float strength, float duration)
    {
        // A stronger shake replaces a weaker one still running; a weaker one never cuts a stronger one short.
        if (_shakeTime > 0f && _shakeStrength * (_shakeTime / _shakeDuration) > strength) return;
        _shakeStrength = strength;
        _shakeDuration = duration;
        _shakeTime = duration;
    }

    private void EndEffects()
    {
        _shakeTime = 0f;
        Feel.CompleteAll();
    }

    private SpriteRenderer TakeSprite(Sprite sprite, Color color, int order)
    {
        SpriteRenderer renderer = _sprites.Find(s => !s.gameObject.activeSelf);
        if (renderer == null)
        {
            renderer = new GameObject("Fx").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(transform, false);
            _sprites.Add(renderer);
        }
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingOrder = order;
        renderer.transform.rotation = Quaternion.identity;
        renderer.transform.localScale = Vector3.one;
        renderer.gameObject.SetActive(true);
        return renderer;
    }

    private static void Release(SpriteRenderer renderer) => renderer.gameObject.SetActive(false);
}
