using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelLoader : MonoBehaviour
{
    [Header("Level Complete UI")]
    public GameObject levelCompletePanel;

    void Start()
    {
        // Make sure the level complete panel starts hidden
        if (levelCompletePanel != null)
            levelCompletePanel.SetActive(false);
    }

    public void CompleteLevel()
    {
        Debug.Log("Level Complete!");

        if (levelCompletePanel != null)
        {
            levelCompletePanel.SetActive(true);
        }

        Time.timeScale = 0f;
    }

    public void ReplayLevel()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void LoadNextLevel()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex + 1);
    }

    // Called by the back button (top-left)
    public void LoadPreviousLevel()
    {
        Time.timeScale = 1f;

        int previousScene = SceneManager.GetActiveScene().buildIndex - 1;

        if (previousScene >= 0)
        {
            SceneManager.LoadScene(previousScene);
        }
        else
        {
            Debug.Log("No previous scene to load.");
        }
    }
}