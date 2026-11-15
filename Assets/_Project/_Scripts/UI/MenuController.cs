using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuController : MonoBehaviour
{
    [SerializeField] private GameObject _mainMenu;
/*    [SerializeField] private GameObject _optionsMenu;*/
    [SerializeField] private GameObject _bulletsMenu;

    private void Start()
    {
        // A browser page cannot be quit: the web build hides the button that calls QuitGame.
        if (Application.platform != RuntimePlatform.WebGLPlayer) return;
        foreach (var button in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include))
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentMethodName(i) == nameof(QuitGame))
                    button.gameObject.SetActive(false);
    }

    public void PlayGame()
    {
        SceneManager.LoadScene(1);
    }
    public void QuitGame()
    {
        #if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
        #else
                Application.Quit();
        #endif
    }

    public void BulletMenu()
    {
        _mainMenu.SetActive(false);
        _bulletsMenu.SetActive(true);
    }
/*    public void OptionsMenu()
    {
        _mainMenu.SetActive(false);
        _optionsMenu.SetActive(true);
    }*/
    public void BackToMainMenu()
    {
        _mainMenu.SetActive(true);
/*        _optionsMenu.SetActive(false);*/
        _bulletsMenu.SetActive(false);
    }
}
