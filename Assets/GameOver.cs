using Fungus;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// End screen. Shows a game over (a stat ran out) or, when <see cref="Won"/> is set, a win screen
/// for helping every toy on the island.
/// </summary>
public class GameOver : MonoBehaviour
{
    [SerializeField] private Text GameOverTextLabel;

    [SerializeField] private AudioClip gameOverMusic;

    [Header("Win screen")]
    [SerializeField] private AudioClip gameWonMusic;
    [SerializeField] private Image titleImage;
    [SerializeField] private Sprite winTitleSprite;
    [Tooltip("The logo is taller than the Game Over title art, so it is shrunk to fit the same space.")]
    [SerializeField] private float winTitleScale = 0.55f;
    [Tooltip("Text that is white over the reaper art and needs to turn dark on the white win panel.")]
    [SerializeField] private Text[] darkTextOnWin;
    [SerializeField] private Color winTextColor = new Color(0.29f, 0.17f, 0.42f, 1f);
    [Tooltip("Moves the win text down so it sits below the logo.")]
    [SerializeField] private float winTextOffset = -320f;
    [Tooltip("Objects hidden on the win screen, such as the grim reaper.")]
    [SerializeField] private GameObject[] hideOnWin;
    [SerializeField] private SuccessEffects celebration;
    [Tooltip("{name} is replaced with the mayor's name.")]
    [TextArea(4, 12)]
    [SerializeField] private string winText =
        "Every toy on the Isle of Misfits came to you with a quandary, and every one of them is still here. " +
        "The paint is chipped and a few squeakers have gone quiet, but the toys are together, and for the first " +
        "time in a long while they are hopeful. Tonight the whole island throws a party in the town square " +
        "in honour of Mayor {name}. Somewhere out there, a child is still looking for a toy just like them.";

    public static string GameOverText;
    public static bool Won;

    private void Awake()
    {
        if (Won)
        {
            var playerName = string.IsNullOrWhiteSpace(GetName.PlayerName) ? "Quandary" : GetName.PlayerName;
            GameOverTextLabel.text = winText.Replace("{name}", playerName);

            if (titleImage != null && winTitleSprite != null)
            {
                // The title's drop-in animation drives its scale and position, so resize its box instead,
                // and hang it from its top edge so the taller logo stays on screen.
                titleImage.sprite = winTitleSprite;
                titleImage.preserveAspect = true;
                var rt = titleImage.rectTransform;
                rt.sizeDelta *= winTitleScale;
                rt.pivot = new Vector2(0.5f, 1f);
                var c = titleImage.color;
                titleImage.color = new Color(c.r, c.g, c.b, 1f);
            }

            // The Game Over text is white over the dark reaper art; with the reaper hidden the panel is white.
            GameOverTextLabel.color = winTextColor;
            GameOverTextLabel.rectTransform.anchoredPosition += new Vector2(0f, winTextOffset);
            if (darkTextOnWin != null)
            {
                foreach (var t in darkTextOnWin)
                {
                    if (t != null) t.color = winTextColor;
                }
            }

            foreach (var go in hideOnWin)
            {
                if (go != null) go.SetActive(false);
            }
        }
        else
        {
            GameOverTextLabel.text = GameOverText;
        }
    }

    private void Start()
    {
        // The persistent "Menu UI" object from the main menu owns the music player.
        // GameOverUI has its own PlayMusic too, but its AudioSource is disabled, so pick one that can play.
        PlayMusic music = null;
        foreach (var candidate in FindObjectsOfType<PlayMusic>())
        {
            var source = candidate.GetComponent<AudioSource>();
            if (source != null && source.isActiveAndEnabled)
            {
                music = candidate;
                break;
            }
        }
        var clip = Won ? gameWonMusic : gameOverMusic;
        if (music != null && clip != null)
        {
            music.FadeUp(0.01f);
            music.PlaySelectedMusic(clip);
        }

        if (Won && celebration != null)
        {
            celebration.Play();
            Invoke(nameof(Celebrate), 1.5f);
        }
    }

    private void Celebrate()
    {
        celebration.Play();
    }

    public void ReturnToMainMenu()
    {
        Won = false;
        var menuUi = GameObject.Find("Menu UI");
        if (menuUi != null)
        {
            Destroy(menuUi);
        }
        SceneLoader.LoadScene("MainMenu", Texture2D.blackTexture);
    }
}
