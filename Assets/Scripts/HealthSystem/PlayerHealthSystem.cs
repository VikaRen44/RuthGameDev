using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using KinematicCharacterController;

public class PlayerHealthSystem : MonoBehaviour
{
    [Header("Health (Minecraft Style)")]
    [Min(1)] public int maxHearts = 6;
    public int currentHearts = 6;

    [Header("UI")]
    public HeartBarGenerator heartBar;

    [Header("Game Over UI")]
    [Tooltip("Assign the GameOver panel root here.")]
    public GameObject gameOverUI;

    [Header("Hit Feedback")]
    public float flashRedDuration = 0.12f;

    [Header("Invincibility")]
    public float invincibleSeconds = 1.0f;

    [Header("Player Flash")]
    public Transform visualRoot;
    public float blinkInterval = 0.08f;

    [Header("Knockback")]
    public Controller playerController;
    public KinematicCharacterMotor playerMotor;
    public float knockbackDuration = 0.12f;

    [Header("Debug")]
    public bool debugLogs = false;

    private bool invincible;
    private Renderer[] cachedRenderers;

    private bool _retryInProgress = false;

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Awake()
    {
        // ✅ APK-SAFE: Always ensure time scale isn't stuck at 0 when this object awakens
        if (Time.timeScale == 0f) Time.timeScale = 1f;

        if (!playerController) playerController = GetComponent<Controller>();
        if (!playerMotor) playerMotor = GetComponent<KinematicCharacterMotor>();
        if (!heartBar) heartBar = FindFirstObjectByType<HeartBarGenerator>();

        CacheRenderers();

        currentHearts = Mathf.Clamp(currentHearts, 0, maxHearts);

        if (heartBar)
        {
            heartBar.Regenerate(maxHearts);
            heartBar.SetHearts(currentHearts);
        }

        if (gameOverUI) gameOverUI.SetActive(false);
    }

    void CacheRenderers()
    {
        Transform root = visualRoot ? visualRoot : transform;
        cachedRenderers = root.GetComponentsInChildren<Renderer>(true);
    }

    public bool IsInvincible() => invincible;

    public bool CanHeal() => currentHearts < maxHearts;

    public bool Heal(int hearts)
    {
        int amount = Mathf.Abs(hearts);
        if (amount <= 0) return false;

        int before = currentHearts;
        currentHearts = Mathf.Clamp(currentHearts + amount, 0, maxHearts);

        if (heartBar) heartBar.SetHearts(currentHearts);
        return currentHearts > before;
    }

    public void TakeDamage(int hearts, Vector3 knockDir, float knockbackStrength)
    {
        if (invincible) return;

        currentHearts -= Mathf.Abs(hearts);
        currentHearts = Mathf.Clamp(currentHearts, 0, maxHearts);

        if (heartBar) heartBar.SetHearts(currentHearts);

        StartCoroutine(InvincibilityRoutine());

        if (knockbackStrength > 0)
            StartCoroutine(KnockbackRoutine(knockDir, knockbackStrength));

        if (currentHearts <= 0)
            GameOver();
    }

    IEnumerator InvincibilityRoutine()
    {
        invincible = true;

        float t = 0f;
        bool visible = true;

        while (t < invincibleSeconds)
        {
            visible = !visible;
            SetRenderersVisible(visible);

            // ✅ Use realtime so this still works correctly if timeScale changes
            yield return new WaitForSecondsRealtime(blinkInterval);
            t += blinkInterval;
        }

        SetRenderersVisible(true);
        invincible = false;
    }

    void SetRenderersVisible(bool visible)
    {
        if (cachedRenderers == null) return;

        foreach (var r in cachedRenderers)
            if (r) r.enabled = visible;
    }

    IEnumerator KnockbackRoutine(Vector3 dir, float strength)
    {
        if (!playerMotor) yield break;

        dir.y = 0f;
        if (dir.sqrMagnitude <= 0.0001f) yield break;
        dir.Normalize();

        float t = 0f;
        while (t < knockbackDuration)
        {
            Vector3 delta = dir * strength * Time.deltaTime;
            playerMotor.SetPosition(playerMotor.TransientPosition + delta);

            t += Time.deltaTime;
            yield return null;
        }
    }

    void GameOver()
    {
        if (debugLogs) Debug.Log("[PlayerHealthSystem] GAME OVER -> Time.timeScale = 0");

        Time.timeScale = 0f;

        if (gameOverUI)
            gameOverUI.SetActive(true);
    }

    // Called by retry button
    public void RetryGame()
    {
        if (_retryInProgress) return;
        _retryInProgress = true;

        if (debugLogs) Debug.Log("[PlayerHealthSystem] RetryGame pressed");

        // ✅ Unpause immediately
        Time.timeScale = 1f;

        // Hide UI now (in case the UI object persists)
        if (gameOverUI) gameOverUI.SetActive(false);

        // ✅ Reload current scene directly
        int idx = SceneManager.GetActiveScene().buildIndex;
        SceneManager.LoadScene(idx);
    }

    // ✅ Runs AFTER the new scene loads
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(PostLoadReset());
    }

    private IEnumerator PostLoadReset()
    {
        // wait 1 frame so everything in the new scene initializes
        yield return null;

        // ✅ guarantee we are not stuck paused
        Time.timeScale = 1f;

        // Safety: some systems pause audio too
        AudioListener.pause = false;

        // Re-enable controls if some script disabled them during game over/pause
        if (playerMotor) playerMotor.enabled = true;
        if (playerController) playerController.enabled = true;

        var pi = GetComponent<PlayerInput>();
        if (pi) pi.enabled = true;

        // Hide game over UI again just in case
        if (gameOverUI) gameOverUI.SetActive(false);

        _retryInProgress = false;

        if (debugLogs) Debug.Log("[PlayerHealthSystem] PostLoadReset complete (Time.timeScale forced to 1)");
    }
}