using UnityEngine;

public class LevelIntroUI : MonoBehaviour
{
    public float displayDuration = 3f;
    public float questDelay = 2f;

    private CanvasGroup canvasGroup;

    public GameObject questText;   // Drag QuestText here in Inspector

    void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
    }

    void Start()
    {
        StartCoroutine(ShowIntro());
    }

    System.Collections.IEnumerator ShowIntro()
    {
        canvasGroup.alpha = 1;

        // Wait while intro is visible
        yield return new WaitForSeconds(displayDuration);

        // Fade out
        float t = 0;
        while (t < 1)
        {
            t += Time.deltaTime;
            canvasGroup.alpha = 1 - t;
            yield return null;
        }

        // Disable intro panel
        gameObject.SetActive(false);

        // Wait 2 seconds
        yield return new WaitForSeconds(questDelay);

        // Show quest text
        if (questText != null)
            questText.SetActive(true);
    }
}