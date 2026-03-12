using UnityEngine;
using UnityEngine.UI;

public class HeartBarGenerator : MonoBehaviour
{
    [Header("Hearts")]
    [Tooltip("UI prefab for a single heart. Must have an Image on root OR in children.")]
    public GameObject heartPrefab;

    [Min(1)]
    public int maxHearts = 6;

    [Header("Visuals")]
    public Color fullColor = Color.white;
    public Color emptyColor = new Color(0.4f, 0.4f, 0.4f, 1f);

    [Header("Damage Flash")]
    public Color flashRedColor = new Color(1f, 0.2f, 0.2f, 1f);

    [HideInInspector] public Image[] hearts;

    void Awake()
    {
        Regenerate(maxHearts);
    }

    /// <summary>
    /// Destroys existing hearts and rebuilds the row.
    /// </summary>
    public void Regenerate(int newMaxHearts)
    {
        maxHearts = Mathf.Max(1, newMaxHearts);

        // Remove old hearts
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Destroy(transform.GetChild(i).gameObject);
        }

        hearts = new Image[maxHearts];

        for (int i = 0; i < maxHearts; i++)
        {
            GameObject h = Instantiate(heartPrefab, transform);

            // image can be on root OR child
            var img = h.GetComponent<Image>();
            if (!img) img = h.GetComponentInChildren<Image>(true);

            hearts[i] = img;
        }

        // default: start full
        SetHearts(maxHearts);
    }

    /// <summary>
    /// Sets full/empty hearts based on currentHearts.
    /// </summary>
    public void SetHearts(int currentHearts)
    {
        if (hearts == null || hearts.Length == 0) return;

        currentHearts = Mathf.Clamp(currentHearts, 0, maxHearts);

        for (int i = 0; i < hearts.Length; i++)
        {
            if (!hearts[i]) continue;

            bool isFull = i < currentHearts;
            hearts[i].color = isFull ? fullColor : emptyColor;
        }
    }

    /// <summary>
    /// Flash the still-full hearts red for a moment (called by PlayerHealthSystem).
    /// </summary>
    public void FlashFullHeartsRed(int currentHearts)
    {
        if (hearts == null || hearts.Length == 0) return;

        currentHearts = Mathf.Clamp(currentHearts, 0, maxHearts);

        for (int i = 0; i < hearts.Length; i++)
        {
            if (!hearts[i]) continue;

            // Only flash hearts that are currently full
            if (i < currentHearts) hearts[i].color = flashRedColor;
        }
    }
}
