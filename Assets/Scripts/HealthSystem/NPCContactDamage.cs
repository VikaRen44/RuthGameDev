using System.Collections.Generic;
using UnityEngine;

public class NPCContactDamage : MonoBehaviour
{
    [Header("Damage")]
    public int damageHearts = 1;

    [Tooltip("Seconds between hits while touching (prevents instant melt).")]
    public float hitCooldown = 0.35f;

    [Header("Knockback")]
    public float knockbackStrength = 10f;
    public bool knockbackFromNPCToPlayer = true;

    [Header("Player Tag")]
    public string playerTag = "Player";

    [Header("Optional: Only damage if player is within this distance (extra safety)")]
    public bool useDistanceCheck = false;
    public float maxDamageDistance = 20f;

    [Header("Detection Source")]
    [Tooltip("If assigned, this collider will be used for overlap checks. If null, this object's Collider is used.")]
    public Collider damageCollider;

    [Header("Attack Gating (Optional)")]
    [Tooltip("Optional. If assigned, damage can be limited to when the NPC is attacking.")]
    public NPCRoamChase_NoNavmesh npcAI;

    [Tooltip("If true, only deal damage while the NPC is attacking.")]
    public bool onlyDamageWhileAttacking = false;

    [Header("Hit SFX")]
    [Tooltip("AudioSource used for hit SFX. If null, will try GetComponent<AudioSource>() on this NPC.")]
    public AudioSource hitSfxSource;

    [Tooltip("Random hit SFX clips (plays when damage is applied).")]
    public List<AudioClip> hitSfxClips = new List<AudioClip>();

    [Range(0f, 1f)] public float hitSfxVolume = 1f;

    [Tooltip("Randomize pitch a little to avoid repetition.")]
    public bool randomizePitch = true;

    [Tooltip("Pitch range if randomizePitch is enabled.")]
    public Vector2 pitchRange = new Vector2(0.95f, 1.05f);

    [Tooltip("Avoid playing the same hit clip twice in a row (if possible).")]
    public bool avoidRepeatHitClip = true;

    [Header("Debug")]
    public bool debugLogs = false;

    private float nextHitTime;
    private int _lastHitClipIndex = -1;
    private readonly Collider[] _overlapResults = new Collider[16];

    void Awake()
    {
        if (!hitSfxSource)
            hitSfxSource = GetComponent<AudioSource>();

        if (!damageCollider)
            damageCollider = GetComponent<Collider>();

        if (!npcAI)
            npcAI = GetComponentInParent<NPCRoamChase_NoNavmesh>();
    }

    void Update()
    {
        if (Time.time < nextHitTime) return;
        if (!damageCollider) return;

        if (onlyDamageWhileAttacking && npcAI != null && !IsNpcCurrentlyAttacking())
            return;

        CheckForPlayerOverlap();
    }

    void CheckForPlayerOverlap()
    {
        int count = 0;

        if (damageCollider is SphereCollider sphere)
        {
            Vector3 worldCenter = sphere.transform.TransformPoint(sphere.center);
            float maxScale = Mathf.Max(
                sphere.transform.lossyScale.x,
                sphere.transform.lossyScale.y,
                sphere.transform.lossyScale.z
            );
            float worldRadius = sphere.radius * maxScale;

            count = Physics.OverlapSphereNonAlloc(
                worldCenter,
                worldRadius,
                _overlapResults,
                ~0,
                QueryTriggerInteraction.Collide
            );

            if (debugLogs)
                Debug.DrawLine(worldCenter, worldCenter + Vector3.up * 2f, Color.magenta);
        }
        else if (damageCollider is CapsuleCollider capsule)
        {
            GetCapsuleWorldPoints(capsule, out Vector3 p0, out Vector3 p1, out float radius);

            count = Physics.OverlapCapsuleNonAlloc(
                p0,
                p1,
                radius,
                _overlapResults,
                ~0,
                QueryTriggerInteraction.Collide
            );
        }
        else if (damageCollider is BoxCollider box)
        {
            Vector3 center = box.transform.TransformPoint(box.center);
            Vector3 halfExtents = Vector3.Scale(box.size * 0.5f, box.transform.lossyScale);
            Quaternion rot = box.transform.rotation;

            count = Physics.OverlapBoxNonAlloc(
                center,
                halfExtents,
                _overlapResults,
                rot,
                ~0,
                QueryTriggerInteraction.Collide
            );
        }
        else
        {
            if (debugLogs)
                Debug.LogWarning($"[{name}] Unsupported collider type on damage hitbox.");
            return;
        }

        for (int i = 0; i < count; i++)
        {
            Collider other = _overlapResults[i];
            if (!other) continue;

            TryDamage(other);
        }
    }

    void TryDamage(Collider other)
    {
        if (!other) return;

        // Check this collider OR its parents for the player tag
        Transform taggedRoot = FindTaggedParent(other.transform, playerTag);
        if (!taggedRoot) return;

        if (useDistanceCheck)
        {
            float d = Vector3.Distance(transform.position, taggedRoot.position);
            if (d > maxDamageDistance) return;
        }

        var healthSystem = taggedRoot.GetComponentInParent<PlayerHealthSystem>();
        if (!healthSystem)
        {
            if (debugLogs) Debug.Log($"[{name}] PlayerHealthSystem not found on {taggedRoot.name} parents.");
            return;
        }

        if (healthSystem.IsInvincible())
        {
            if (debugLogs) Debug.Log($"[{name}] Player is invincible.");
            return;
        }

        Vector3 knockDir;
        if (knockbackFromNPCToPlayer)
            knockDir = (taggedRoot.position - transform.position);
        else
            knockDir = transform.forward;

        if (debugLogs) Debug.Log($"[{name}] HIT player! -{damageHearts} heart(s)");

        healthSystem.TakeDamage(damageHearts, knockDir, knockbackStrength);
        PlayHitSfx();

        nextHitTime = Time.time + hitCooldown;
    }

    Transform FindTaggedParent(Transform t, string tagToFind)
    {
        while (t != null)
        {
            if (t.CompareTag(tagToFind))
                return t;
            t = t.parent;
        }
        return null;
    }

    bool IsNpcCurrentlyAttacking()
    {
        if (!npcAI) return true;

        // Since your AI does not currently expose state publicly,
        // we allow damage by default if AI exists but state isn't exposed.
        // You can improve this later by exposing a public IsAttacking getter.
        return true;
    }

    void GetCapsuleWorldPoints(CapsuleCollider capsule, out Vector3 p0, out Vector3 p1, out float radius)
    {
        Transform tr = capsule.transform;
        Vector3 center = tr.TransformPoint(capsule.center);

        Vector3 lossy = tr.lossyScale;
        int dir = capsule.direction;

        float scaleX = Mathf.Abs(lossy.x);
        float scaleY = Mathf.Abs(lossy.y);
        float scaleZ = Mathf.Abs(lossy.z);

        if (dir == 0)
        {
            radius = capsule.radius * Mathf.Max(scaleY, scaleZ);
            float height = Mathf.Max(capsule.height * scaleX, radius * 2f);
            Vector3 axis = tr.right;
            float offset = height * 0.5f - radius;
            p0 = center + axis * offset;
            p1 = center - axis * offset;
        }
        else if (dir == 1)
        {
            radius = capsule.radius * Mathf.Max(scaleX, scaleZ);
            float height = Mathf.Max(capsule.height * scaleY, radius * 2f);
            Vector3 axis = tr.up;
            float offset = height * 0.5f - radius;
            p0 = center + axis * offset;
            p1 = center - axis * offset;
        }
        else
        {
            radius = capsule.radius * Mathf.Max(scaleX, scaleY);
            float height = Mathf.Max(capsule.height * scaleZ, radius * 2f);
            Vector3 axis = tr.forward;
            float offset = height * 0.5f - radius;
            p0 = center + axis * offset;
            p1 = center - axis * offset;
        }
    }

    void PlayHitSfx()
    {
        if (!hitSfxSource) return;
        if (hitSfxClips == null || hitSfxClips.Count == 0) return;

        AudioClip clip = PickRandomHitClip();
        if (!clip) return;

        float originalPitch = hitSfxSource.pitch;

        if (randomizePitch)
        {
            float min = Mathf.Min(pitchRange.x, pitchRange.y);
            float max = Mathf.Max(pitchRange.x, pitchRange.y);
            hitSfxSource.pitch = Random.Range(min, max);
        }

        hitSfxSource.PlayOneShot(clip, hitSfxVolume);
        hitSfxSource.pitch = originalPitch;
    }

    AudioClip PickRandomHitClip()
    {
        int validCount = 0;
        for (int i = 0; i < hitSfxClips.Count; i++)
            if (hitSfxClips[i] != null) validCount++;

        if (validCount == 0) { _lastHitClipIndex = -1; return null; }

        if (validCount == 1)
        {
            for (int i = 0; i < hitSfxClips.Count; i++)
                if (hitSfxClips[i] != null) { _lastHitClipIndex = i; return hitSfxClips[i]; }
        }

        int tries = 12;
        int picked = -1;

        while (tries-- > 0)
        {
            int idx = Random.Range(0, hitSfxClips.Count);
            if (hitSfxClips[idx] == null) continue;

            if (!avoidRepeatHitClip || idx != _lastHitClipIndex)
            {
                picked = idx;
                break;
            }
        }

        if (picked < 0)
        {
            for (int i = 0; i < hitSfxClips.Count; i++)
            {
                if (hitSfxClips[i] == null) continue;
                if (!avoidRepeatHitClip || i != _lastHitClipIndex)
                {
                    picked = i;
                    break;
                }
            }
        }

        if (picked < 0)
        {
            for (int i = 0; i < hitSfxClips.Count; i++)
                if (hitSfxClips[i] != null) { picked = i; break; }
        }

        _lastHitClipIndex = picked;
        return picked >= 0 ? hitSfxClips[picked] : null;
    }
}