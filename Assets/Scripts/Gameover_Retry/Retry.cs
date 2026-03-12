using UnityEngine;
using UnityEngine.SceneManagement;

public class RetrySceneButton : MonoBehaviour
{
    public void RetryScene()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;

        Scene currentScene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(currentScene.buildIndex);
    }
}