using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Plays music and sound effects from gameplay events. Clips load from Resources/Audio by name; a missing clip is
/// skipped. Independent of Feel.Enabled (sound is not animation). Lives for the whole session next to FeelDirector.
/// Music: menu theme in the menu scene (build index 0), game theme in play (ducked while paused), stopped with a
/// jingle at game over and restarted on retry.
/// </summary>
public class SoundDirector : MonoBehaviour
{
    private const float MusicVolume = 0.4f;
    private const float PausedMusicVolume = 0.12f;
    private const int PitchedVoices = 8;
    private const int MenuScene = 0;

    private AudioSource _music;
    private AudioSource _sfx;
    private readonly AudioSource[] _pitched = new AudioSource[PitchedVoices];
    private int _nextPitched;
    private Scene _boundScene;

    private AudioClip _menuTheme, _gameTheme;
    private AudioClip _shoot, _shotgun, _sniperCharge, _sniper, _grenade, _grenadeBlast, _enemyShoot, _playerHit;
    private AudioClip _powerUp, _powerDown, _gameOver, _click;
    private AudioClip[] _enemyHit, _enemyDie;

    private void Awake()
    {
        _music = CreateSource(true);
        _sfx = CreateSource(false);
        for (int i = 0; i < _pitched.Length; i++) _pitched[i] = CreateSource(false);

        _menuTheme = Load("music-menu");
        _gameTheme = Load("music-game");
        _shoot = Load("sfx-shoot");
        _shotgun = Load("sfx-shotgun");
        _sniperCharge = Load("sfx-sniper-charge");
        _sniper = Load("sfx-sniper");
        _grenade = Load("sfx-grenade");
        _grenadeBlast = Load("sfx-grenade-blast");
        _enemyShoot = Load("sfx-enemy-shoot");
        _enemyHit = new[] { Load("sfx-enemy-hit-1"), Load("sfx-enemy-hit-2"), Load("sfx-enemy-hit-3") };
        _enemyDie = new[] { Load("sfx-enemy-die-1"), Load("sfx-enemy-die-2"), Load("sfx-enemy-die-3") };
        _playerHit = Load("sfx-player-hit");
        _powerUp = Load("sfx-powerup");
        _powerDown = Load("sfx-powerdown");
        _gameOver = Load("sfx-gameover");
        _click = Load("ui-click");
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        GameEvents.PlayerFired += OnPlayerFired;
        GameEvents.SniperCharged += OnSniperCharged;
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
        GameEvents.PlayerFired -= OnPlayerFired;
        GameEvents.SniperCharged -= OnSniperCharged;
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

    /// <summary>Picks the scene's music and hooks the click sound to its buttons. Once per scene.</summary>
    private void Bind(Scene scene)
    {
        if (scene == _boundScene) return;
        _boundScene = scene;

        PlayMusic(scene.buildIndex == MenuScene ? _menuTheme : _gameTheme);
        foreach (var root in scene.GetRootGameObjects())
            foreach (var button in root.GetComponentsInChildren<Button>(true))
                button.onClick.AddListener(() => Play(_click, 0.8f));
    }

    private void OnLevelChanged(LevelState state)
    {
        switch (state)
        {
            case LevelState.Playing:
                PlayMusic(_gameTheme);
                _music.volume = MusicVolume;
                break;
            case LevelState.Paused:
                _music.volume = PausedMusicVolume;
                break;
            case LevelState.Lost:
                _music.Stop();
                _music.clip = null;
                Play(_gameOver, 0.9f);
                break;
        }
    }

    private void OnPlayerFired(BulletType type, Vector2 position, Vector2 direction)
    {
        switch (type)
        {
            case BulletType.Default: Play(_shoot, 0.45f, 0.08f); break;
            case BulletType.Shotgun: Play(_shotgun, 0.8f, 0.05f); break;
            case BulletType.Sniper: Play(_sniper, 0.8f); break;
            case BulletType.Grenade: Play(_grenade, 0.6f, 0.05f); break;
        }
    }

    private void OnGrenadeExploded(Vector2 centre, float radius) => Play(_grenadeBlast, 0.9f, 0.05f);
    private void OnSniperCharged(Vector2 position, Vector2 direction) => Play(_sniperCharge, 0.6f);
    private void OnEnemyFired(Vector3 position) => Play(_enemyShoot, 0.2f, 0.1f);
    private void OnEnemyHit(EnemyController enemy) => Play(Pick(_enemyHit), 0.6f, 0.08f);
    private void OnEnemyDied(Vector3 position, PlayerColor color) => Play(Pick(_enemyDie), 0.7f, 0.06f);
    private void OnPlayerHit(PlayerController player) => Play(_playerHit, 0.9f);
    private void OnPlayerPoweredUp(PlayerController player, PlayerColor color) => Play(_powerUp, 0.7f);
    private void OnPlayerPoweredDown(PlayerController player) => Play(_powerDown, 0.5f);

    /// <summary>Starts a music loop unless that clip is already playing (resume keeps its position).</summary>
    private void PlayMusic(AudioClip clip)
    {
        if (clip == null || (_music.clip == clip && _music.isPlaying)) return;
        _music.clip = clip;
        _music.volume = MusicVolume;
        _music.Play();
    }

    private void Play(AudioClip clip, float volume, float pitchJitter = 0f)
    {
        if (clip == null) return;
        if (pitchJitter > 0f)
        {
            // Pitched sounds rotate over their own sources, so a new pitch never bends a sound still playing
            // (unless more than PitchedVoices overlap).
            var source = _pitched[_nextPitched];
            _nextPitched = (_nextPitched + 1) % _pitched.Length;
            source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            source.PlayOneShot(clip, volume);
            return;
        }
        _sfx.PlayOneShot(clip, volume);
    }

    private static AudioClip Pick(AudioClip[] clips) => clips[Random.Range(0, clips.Length)];

    private AudioSource CreateSource(bool loop)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        return source;
    }

    private static AudioClip Load(string name) => Resources.Load<AudioClip>("Audio/" + name);
}
