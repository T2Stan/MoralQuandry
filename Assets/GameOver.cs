using Fungus;
using UnityEngine;
using UnityEngine.UI;

public class GameOver : MonoBehaviour
{
    [SerializeField] private Text GameOverTextLabel;

    [SerializeField] private AudioClip gameOverMusic;

    public static string GameOverText;

    private void Awake()
    {
        GameOverTextLabel.text = GameOverText;
    }

    private void Start()
    {
        // The persistent "Menu UI" object from the main menu owns the music player.
        var music = FindObjectOfType<PlayMusic>();
        if (music != null && gameOverMusic != null)
        {
            music.FadeUp(0.01f);
            music.PlaySelectedMusic(gameOverMusic);
        }
    }
    
    public void ReturnToMainMenu()
    {
        var menuUi = GameObject.Find("Menu UI");
        if (menuUi != null)
        {
            Destroy(menuUi);
        }
        SceneLoader.LoadScene("MainMenu", Texture2D.blackTexture);
    }
}