using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class LevelCompleteLoader : MonoBehaviour
{
    public GameObject levelCompleteUI;
    public float delayBeforeLoad = 3f;
    public string nextSceneName;

    public void StartLevelComplete()
    {
        StartCoroutine(LevelCompleteRoutine());
    }

    IEnumerator LevelCompleteRoutine()
    {
        if (levelCompleteUI != null)
            levelCompleteUI.SetActive(true);

        yield return new WaitForSeconds(delayBeforeLoad);

        SceneManager.LoadScene(nextSceneName);
    }
}
