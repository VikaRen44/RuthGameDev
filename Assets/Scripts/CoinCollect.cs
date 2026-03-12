using UnityEngine;

public class CoinCollect : MonoBehaviour
{
    [Header("SFX")]
    public AudioClip collectSfx;
    [Range(0f, 1f)] public float collectVolume = 1f;

    [Tooltip("Optional. If assigned, this AudioSource will be used. If not, PlayClipAtPoint will be used.")]
    public AudioSource sfxSource;

    private bool collected = false;

    void Start()
    {
        Debug.Log("CoinCollect running on: " + gameObject.name);

        if (!sfxSource)
            sfxSource = GetComponent<AudioSource>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected) return;

        Debug.Log("Something entered trigger: " + other.name);

        if (other.CompareTag("Player"))
        {
            collected = true;
            Debug.Log("Player detected");

            if (ScoreManager.Instance != null)
            {
                Debug.Log("Calling AddScore()");
                ScoreManager.Instance.AddScore(1);
            }
            else
            {
                Debug.LogError("ScoreManager.Instance is NULL");
            }

            PlayCollectSfx();

            // Hide coin immediately so it feels collected right away
            HideCoinVisuals();

            // Destroy after short delay so sound can start properly
            Destroy(gameObject, 0.05f);
        }
    }

    void PlayCollectSfx()
    {
        if (collectSfx == null)
        {
            Debug.LogWarning("No collectSfx assigned on: " + gameObject.name);
            return;
        }

        if (sfxSource != null)
        {
            sfxSource.PlayOneShot(collectSfx, collectVolume);
        }
        else
        {
            AudioSource.PlayClipAtPoint(collectSfx, transform.position, collectVolume);
        }
    }

    void HideCoinVisuals()
    {
        Collider col = GetComponent<Collider>();
        if (col) col.enabled = false;

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
            renderers[i].enabled = false;
    }
}