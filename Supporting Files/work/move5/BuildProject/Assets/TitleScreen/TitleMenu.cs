using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class TitleMenu : MonoBehaviour
{
    [SerializeField] private Button startButton;
    [SerializeField] private string gameScene = "SampleScene";

    private void Start()
    {
        startButton.onClick.AddListener(StartGame);
        startButton.Select();
    }

    private void StartGame()
    {
        startButton.interactable = false;
        SceneManager.LoadSceneAsync(gameScene);
    }
}
