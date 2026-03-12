using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

public class NPCRoamChase_NoNavmesh : MonoBehaviour
{
    [Header("Player")]
    public Transform player;
    public string playerTag = "Player";

    [Header("Animator")]
    public Animator anim;

    [Tooltip("Animation state names exactly as they appear in the Animator.")]
    public string idleAnim = "Bear_Idle";
    public string walkAnim = "Bear_Walk";
    public string runAnim = "Bear_Run";
    public string strike1Anim = "Bear_Strike1";
    public string strike2Anim = "Bear_Strike2";

    [Tooltip("How fast to crossfade between animations.")]
    public float animCrossFade = 0.12f;

    [Header("Detection")]
    public float detectionRange = 8f;
    [Range(10f, 180f)] public float fovAngle = 100f;

    [Tooltip("If true, sight will also check for blockers using a raycast.")]
    public bool useLineOfSight = false;

    [Tooltip("Layers considered as sight blockers / world obstacles when Use Line Of Sight is enabled.")]
    public LayerMask obstacleMask = ~0;

    [Tooltip("Optional eyes transform. If set, this is used as the origin for FOV checks.")]
    public Transform eye;

    [Tooltip("If Eye is null, use this height from NPC position.")]
    public float eyeHeight = 1.4f;

    [Tooltip("Aim at player + this height.")]
    public float targetHeight = 1f;

    [Header("Forward Fix")]
    [Tooltip("Enable if the model faces backward relative to Unity forward.")]
    public bool invertForward = true;

    [Header("Movement (No NavMesh)")]
    public float roamSpeed = 1.5f;
    public float chaseSpeed = 4f;

    [Tooltip("How fast the NPC rotates to face its desired movement direction.")]
    public float rotationSpeed = 10f;

    [Header("Attack")]
    [Tooltip("When this close to the player, attack instead of chasing.")]
    public float attackRange = 1.8f;

    [Tooltip("How long one attack lasts.")]
    public float attackDuration = 1.1f;

    [Tooltip("Delay between attacks.")]
    public float attackCooldown = 0.4f;

    [Tooltip("If true, NPC must still see the player before attacking.")]
    public bool requireSightForAttack = true;

    [Header("Roam")]
    [Tooltip("Roam around original spawn position.")]
    public float roamRadius = 5f;
    public float roamRepathTime = 2.5f;
    public float arriveDistance = 0.8f;

    [Header("Lose Target")]
    public float loseTargetAfterSeconds = 1.2f;
    public float loseTargetDistance = 12f;

    [Header("Wall Avoidance (simple steering)")]
    public bool useWallAvoidance = true;
    public float wallDetectDistance = 1.4f;
    public LayerMask wallMask = ~0;
    public float wallAvoidWeight = 1.5f;

    [Header("Avoidance Feelers")]
    public float sideProbeAngle = 35f;
    public float sideProbeDistance = 1.2f;

    [Header("FOV Visual (Play Mode)")]
    public bool showFOVInGame = true;

    [Tooltip("Use an Unlit transparent material if possible. If null, script creates a basic Unlit/Color mat.")]
    public Material fovMaterial;

    [Range(6, 120)]
    public int fovSegments = 30;

    [Tooltip("Lift the FOV mesh a bit so it doesn't z-fight with the floor.")]
    public float fovYOffset = 0.05f;

    [Header("Audio (Optional)")]
    public AudioSource sfxSource;
    public float sfxProximityRange = 12f;
    public List<AudioClip> defaultSfxList = new List<AudioClip>();
    public List<AudioClip> chaseSfxList = new List<AudioClip>();
    [Range(0f, 1f)] public float defaultSfxVolume = 1f;
    [Range(0f, 1f)] public float chaseSfxVolume = 1f;
    public bool stopWhenOutOfRange = true;
    public float sfxSwitchFade = 0f;
    public float outOfRangeFadeOut = 0.4f;
    public bool avoidRepeatClip = true;
    public bool autoCycleWhenClipEnds = false;

    [Header("Optional Gating")]
    public bool disableInsteadOfDestroy = true;
    public bool recheckOnSceneLoaded = true;
    [Range(0, 30)] public int gateDelayFrames = 2;

    [Header("Debug")]
    public bool debugLogs = false;
    public bool debugDrawSightLine = true;

    private bool _gatedOff = false;

    private enum SfxState { None, Default, Chase }
    private SfxState _sfxState = SfxState.None;
    private Coroutine _sfxFadeCo;

    private int _lastDefaultIndex = -1;
    private int _lastChaseIndex = -1;

    private enum NPCState
    {
        Roam,
        Chase,
        Attack
    }

    private NPCState currentState = NPCState.Roam;

    private CharacterController cc;
    private Vector3 roamTarget;
    private Vector3 lastKnownPlayerPos;
    private float repathTimer;
    private float lostTimer;
    private Vector3 spawnPosition;

    private GameObject fovObj;
    private Mesh fovMesh;
    private MeshFilter fovMF;
    private MeshRenderer fovMR;

    private float eyeLocalYawOffset = 0f;

    private bool isAttacking = false;
    private float attackCooldownTimer = 0f;
    private string currentAnim = "";

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        spawnPosition = transform.position;

        if (!sfxSource)
            sfxSource = GetComponent<AudioSource>();

        if (!anim)
            anim = GetComponentInChildren<Animator>();
    }

    private void OnEnable()
    {
        if (recheckOnSceneLoaded)
            SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        if (recheckOnSceneLoaded)
            SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(GateByLevelRoutine());
    }

    void Start()
    {
        StartCoroutine(GateByLevelRoutine());
    }

    private IEnumerator GateByLevelRoutine()
    {
        for (int i = 0; i < gateDelayFrames; i++)
            yield return null;

        if (!IsAllowedOnCurrentLevel())
        {
            _gatedOff = true;

            if (sfxSource && sfxSource.isPlaying)
                sfxSource.Stop();

            if (fovObj) fovObj.SetActive(false);

            if (disableInsteadOfDestroy)
                gameObject.SetActive(false);
            else
                Destroy(gameObject);

            yield break;
        }

        if (_gatedOff)
            _gatedOff = false;

        TryFindPlayer();

        if (eye)
            eyeLocalYawOffset = eye.localEulerAngles.y;

        PickNewRoamTarget(false);

        if (showFOVInGame)
            EnsureFovRuntime();

        UpdateSfxState(force: true);
        PlayAnim(idleAnim);
    }

    private bool IsAllowedOnCurrentLevel()
    {
        return true;
    }

    void Update()
    {
        if (_gatedOff) return;

        if (!player)
        {
            TryFindPlayer();
            if (!player) return;
        }

        if (attackCooldownTimer > 0f)
            attackCooldownTimer -= Time.deltaTime;

        bool canSee = CanSeePlayer();
        float distToPlayer = FlatDist(transform.position, player.position);

        if (debugLogs)
        {
            Debug.Log($"[NPC] State={currentState} | CanSee={canSee} | Dist={distToPlayer:F2} | Attacking={isAttacking}");
        }

        if (isAttacking)
        {
            FacePlayerOnly();

            if (showFOVInGame)
                UpdateFovRuntime();

            UpdateSfxState(force: false);

            if (autoCycleWhenClipEnds)
                HandleAutoCycle();

            return;
        }

        // ----- STATE DECISION -----
        if (canSee)
        {
            lastKnownPlayerPos = player.position;
            lostTimer = 0f;

            if (distToPlayer <= attackRange)
            {
                if (!isAttacking && attackCooldownTimer <= 0f)
                    SetState(NPCState.Attack);
            }
            else
            {
                SetState(NPCState.Chase);
            }
        }
        else
        {
            lostTimer += Time.deltaTime;

            if (lostTimer >= loseTargetAfterSeconds || distToPlayer > loseTargetDistance)
            {
                if (!isAttacking)
                    SetState(NPCState.Roam);
            }
        }

        // ----- STATE EXECUTION -----
        switch (currentState)
        {
            case NPCState.Roam:
                UpdateRoam();
                break;

            case NPCState.Chase:
                UpdateChase();
                break;

            case NPCState.Attack:
                TryStartAttack();
                break;
        }

        if (showFOVInGame)
            UpdateFovRuntime();

        UpdateSfxState(force: false);

        if (autoCycleWhenClipEnds)
            HandleAutoCycle();
    }

    void TryFindPlayer()
    {
        GameObject p = GameObject.FindGameObjectWithTag(playerTag);
        if (p)
        {
            player = p.transform;
            if (debugLogs)
                Debug.Log("[NPC] Found player: " + player.name);
        }
        else if (debugLogs)
        {
            Debug.LogWarning("[NPC] Could not find player with tag: " + playerTag);
        }
    }

    void UpdateRoam()
    {
        repathTimer += Time.deltaTime;

        if (repathTimer >= roamRepathTime || FlatDist(transform.position, roamTarget) <= arriveDistance)
            PickNewRoamTarget(false);

        bool moved = MoveToward(roamTarget, roamSpeed);

        if (moved)
            PlayAnim(walkAnim);
        else
            PlayAnim(idleAnim);
    }

    void UpdateChase()
    {
        bool moved = MoveToward(lastKnownPlayerPos, chaseSpeed);

        if (moved)
            PlayAnim(runAnim);
        else
            PlayAnim(idleAnim);
    }

    void TryStartAttack()
    {
        if (isAttacking) return;

        float distToPlayer = player ? FlatDist(transform.position, player.position) : Mathf.Infinity;
        bool canSee = CanSeePlayer();

        if (distToPlayer > attackRange || (requireSightForAttack && !canSee))
        {
            SetState(canSee ? NPCState.Chase : NPCState.Roam);
            return;
        }

        StartCoroutine(AttackRoutine());
    }

    IEnumerator AttackRoutine()
    {
        isAttacking = true;
        attackCooldownTimer = attackCooldown;

        FacePlayerOnly();

        string chosenAttack = Random.value < 0.5f ? strike1Anim : strike2Anim;
        PlayAnim(chosenAttack, true);

        float timer = 0f;
        while (timer < attackDuration)
        {
            timer += Time.deltaTime;
            FacePlayerOnly();
            yield return null;
        }

        isAttacking = false;

        if (!player)
        {
            SetState(NPCState.Roam);
            yield break;
        }

        float distToPlayer = FlatDist(transform.position, player.position);
        bool canSee = CanSeePlayer();

        if (distToPlayer <= attackRange && (!requireSightForAttack || canSee) && attackCooldownTimer <= 0f)
            SetState(NPCState.Attack);
        else if (canSee)
            SetState(NPCState.Chase);
        else
            SetState(NPCState.Roam);
    }

    void SetState(NPCState newState)
    {
        if (currentState == newState)
            return;

        if (debugLogs)
            Debug.Log($"[NPC] State change: {currentState} -> {newState}");

        currentState = newState;
    }

    void PickNewRoamTarget(bool immediate)
    {
        repathTimer = 0f;

        Vector2 r = Random.insideUnitCircle * roamRadius;
        roamTarget = new Vector3(
            spawnPosition.x + r.x,
            transform.position.y,
            spawnPosition.z + r.y
        );

        if (immediate)
            MoveToward(roamTarget, roamSpeed);
    }

    bool MoveToward(Vector3 target, float speed)
    {
        Vector3 to = target - transform.position;
        to.y = 0f;

        if (to.sqrMagnitude < 0.01f)
            return false;

        Vector3 desiredDir = to.normalized;

        if (useWallAvoidance)
        {
            Vector3 avoid = GetAvoidanceDirection(desiredDir);
            if (avoid.sqrMagnitude > 0.0001f)
                desiredDir = (desiredDir + avoid * wallAvoidWeight).normalized;
        }

        RotateRootToFace(desiredDir);

        Vector3 step = desiredDir * speed * Time.deltaTime;

        if (cc != null)
            cc.Move(step);
        else
            transform.position += step;

        return step.sqrMagnitude > 0.000001f;
    }

    void FacePlayerOnly()
    {
        if (!player) return;

        Vector3 dir = player.position - transform.position;
        dir.y = 0f;

        if (dir.sqrMagnitude <= 0.0001f)
            return;

        RotateRootToFace(dir.normalized);
    }

    void RotateRootToFace(Vector3 desiredDirFlat)
    {
        if (desiredDirFlat.sqrMagnitude < 0.0001f)
            return;

        float desiredYaw = Quaternion.LookRotation(desiredDirFlat).eulerAngles.y;

        if (eye)
            desiredYaw -= eyeLocalYawOffset;

        if (invertForward)
            desiredYaw += 180f;

        Quaternion targetRot = Quaternion.Euler(0f, desiredYaw, 0f);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
    }

    void PlayAnim(string stateName, bool forceRestart = false)
    {
        if (!anim || string.IsNullOrWhiteSpace(stateName))
            return;

        if (!forceRestart && currentAnim == stateName)
            return;

        anim.CrossFade(stateName, animCrossFade, 0, 0f);
        currentAnim = stateName;
    }

    Vector3 GetForwardFlat()
    {
        Vector3 f = eye ? eye.forward : transform.forward;

        if (invertForward)
            f = -f;

        f.y = 0f;

        if (f.sqrMagnitude > 0.0001f)
            f.Normalize();

        return f;
    }

    bool IsPlayerTransform(Transform t)
    {
        if (!player || t == null) return false;
        return t == player || t.IsChildOf(player) || player.IsChildOf(t);
    }

    bool IsSelfTransform(Transform t)
    {
        if (t == null) return false;
        return t == transform || t.IsChildOf(transform) || transform.IsChildOf(t);
    }

    bool CanSeePlayer()
    {
        if (!player) return false;

        Vector3 origin = eye ? eye.position : transform.position + Vector3.up * eyeHeight;
        Vector3 target = player.position + Vector3.up * targetHeight;

        Vector3 to = target - origin;
        float dist = to.magnitude;

        if (dist > detectionRange)
            return false;

        if (dist <= 0.001f)
            return true;

        Vector3 dir3D = to.normalized;

        Vector3 fwd = GetForwardFlat();
        Vector3 flatDir = target - origin;
        flatDir.y = 0f;

        if (flatDir.sqrMagnitude > 0.0001f)
            flatDir.Normalize();
        else
            flatDir = dir3D;

        float ang = Vector3.Angle(fwd, flatDir);

        if (debugDrawSightLine)
        {
            Debug.DrawLine(origin, target, ang <= fovAngle * 0.5f ? Color.green : Color.red);
        }

        if (ang > fovAngle * 0.5f)
            return false;

        if (!useLineOfSight)
            return true;

        if (Physics.Raycast(origin, dir3D, out RaycastHit hit, dist, obstacleMask, QueryTriggerInteraction.Ignore))
        {
            if (IsSelfTransform(hit.transform))
                return true;

            if (IsPlayerTransform(hit.transform))
                return true;

            if (debugLogs)
                Debug.Log("[NPC] LOS blocked by: " + hit.collider.name);

            return false;
        }

        return true;
    }

    Vector3 GetAvoidanceDirection(Vector3 desiredDir)
    {
        Vector3 origin = transform.position + Vector3.up * 0.6f;

        Vector3 forward = desiredDir.normalized;
        Vector3 left = Quaternion.AngleAxis(-sideProbeAngle, Vector3.up) * forward;
        Vector3 right = Quaternion.AngleAxis(sideProbeAngle, Vector3.up) * forward;

        bool hitForward = Physics.Raycast(origin, forward, wallDetectDistance, wallMask, QueryTriggerInteraction.Ignore);
        bool hitLeft = Physics.Raycast(origin, left, sideProbeDistance, wallMask, QueryTriggerInteraction.Ignore);
        bool hitRight = Physics.Raycast(origin, right, sideProbeDistance, wallMask, QueryTriggerInteraction.Ignore);

        if (!hitForward && !hitLeft && !hitRight)
            return Vector3.zero;

        if (hitForward)
        {
            if (!hitLeft && hitRight) return left;
            if (hitLeft && !hitRight) return right;
            if (!hitLeft && !hitRight)
            {
                float leftScore = SampleDirectionClearance(origin, left, sideProbeDistance);
                float rightScore = SampleDirectionClearance(origin, right, sideProbeDistance);
                return leftScore >= rightScore ? left : right;
            }
        }

        if (hitLeft && !hitRight) return right;
        if (hitRight && !hitLeft) return left;

        return Vector3.zero;
    }

    float SampleDirectionClearance(Vector3 origin, Vector3 dir, float distance)
    {
        if (Physics.Raycast(origin, dir, out RaycastHit hit, distance, wallMask, QueryTriggerInteraction.Ignore))
            return hit.distance;

        return distance;
    }

    float FlatDist(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    void UpdateSfxState(bool force)
    {
        if (!sfxSource || !player) return;

        float dist = Vector3.Distance(transform.position, player.position);
        bool inProximity = dist <= sfxProximityRange;

        SfxState desired;

        if ((currentState == NPCState.Chase || currentState == NPCState.Attack) && HasAny(chaseSfxList))
        {
            desired = SfxState.Chase;
        }
        else
        {
            if (!inProximity && stopWhenOutOfRange)
                desired = SfxState.None;
            else
                desired = HasAny(defaultSfxList) ? SfxState.Default : SfxState.None;
        }

        if (!force && desired == _sfxState) return;

        ApplySfxState(desired);
    }

    void ApplySfxState(SfxState desired)
    {
        _sfxState = desired;

        if (_sfxFadeCo != null)
        {
            StopCoroutine(_sfxFadeCo);
            _sfxFadeCo = null;
        }

        switch (desired)
        {
            case SfxState.None:
                {
                    float fade = outOfRangeFadeOut > 0f ? outOfRangeFadeOut : sfxSwitchFade;

                    if (fade > 0f && sfxSource && sfxSource.isPlaying)
                        _sfxFadeCo = StartCoroutine(FadeOutAndStop(fade));
                    else if (sfxSource)
                        sfxSource.Stop();

                    break;
                }

            case SfxState.Default:
                {
                    AudioClip clip = PickRandomClip(defaultSfxList, ref _lastDefaultIndex);
                    PlayClip(clip, defaultSfxVolume);
                    break;
                }

            case SfxState.Chase:
                {
                    AudioClip clip = PickRandomClip(chaseSfxList, ref _lastChaseIndex);
                    PlayClip(clip, chaseSfxVolume);
                    break;
                }
        }
    }

    void HandleAutoCycle()
    {
        if (!sfxSource) return;
        if (_sfxState == SfxState.None) return;

        if (!sfxSource.isPlaying)
        {
            if (_sfxState == SfxState.Default)
                PlayClip(PickRandomClip(defaultSfxList, ref _lastDefaultIndex), defaultSfxVolume);
            else if (_sfxState == SfxState.Chase)
                PlayClip(PickRandomClip(chaseSfxList, ref _lastChaseIndex), chaseSfxVolume);
        }
    }

    void PlayClip(AudioClip clip, float volume)
    {
        if (!sfxSource || clip == null) return;

        if (sfxSource.isPlaying && sfxSource.clip == clip)
        {
            sfxSource.volume = volume;
            sfxSource.loop = !autoCycleWhenClipEnds;
            return;
        }

        if (sfxSwitchFade > 0f && sfxSource.isPlaying)
        {
            _sfxFadeCo = StartCoroutine(FadeSwap(clip, volume, sfxSwitchFade, !autoCycleWhenClipEnds));
            return;
        }

        sfxSource.clip = clip;
        sfxSource.loop = !autoCycleWhenClipEnds;
        sfxSource.volume = volume;
        sfxSource.Play();
    }

    AudioClip PickRandomClip(List<AudioClip> list, ref int lastIndex)
    {
        if (!HasAny(list))
        {
            lastIndex = -1;
            return null;
        }

        int validCount = 0;
        for (int i = 0; i < list.Count; i++)
            if (list[i] != null) validCount++;

        if (validCount == 0)
        {
            lastIndex = -1;
            return null;
        }

        if (validCount == 1)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null)
                {
                    lastIndex = i;
                    return list[i];
                }
            }
        }

        int tries = 12;
        int picked = -1;

        while (tries-- > 0)
        {
            int idx = UnityEngine.Random.Range(0, list.Count);
            if (list[idx] == null) continue;

            if (!avoidRepeatClip || idx != lastIndex)
            {
                picked = idx;
                break;
            }
        }

        if (picked < 0)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) continue;
                if (!avoidRepeatClip || i != lastIndex)
                {
                    picked = i;
                    break;
                }
            }
        }

        if (picked < 0)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null)
                {
                    picked = i;
                    break;
                }
            }
        }

        lastIndex = picked;
        return picked >= 0 ? list[picked] : null;
    }

    bool HasAny(List<AudioClip> list)
    {
        if (list == null || list.Count == 0) return false;

        for (int i = 0; i < list.Count; i++)
            if (list[i] != null) return true;

        return false;
    }

    IEnumerator FadeOutAndStop(float fadeTime)
    {
        if (!sfxSource) yield break;

        float startVol = sfxSource.volume;
        float t = 0f;

        while (t < fadeTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / fadeTime);
            sfxSource.volume = Mathf.Lerp(startVol, 0f, k);
            yield return null;
        }

        sfxSource.Stop();
        sfxSource.volume = startVol;
    }

    IEnumerator FadeSwap(AudioClip newClip, float newVol, float fadeTime, bool loopAfterSwap)
    {
        if (!sfxSource) yield break;

        float startVol = sfxSource.volume;
        float t = 0f;

        while (t < fadeTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / fadeTime);
            sfxSource.volume = Mathf.Lerp(startVol, 0f, k);
            yield return null;
        }

        sfxSource.Stop();
        sfxSource.clip = newClip;
        sfxSource.loop = loopAfterSwap;
        sfxSource.volume = 0f;
        sfxSource.Play();

        t = 0f;
        while (t < fadeTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / fadeTime);
            sfxSource.volume = Mathf.Lerp(0f, newVol, k);
            yield return null;
        }

        sfxSource.volume = newVol;
    }

    void EnsureFovRuntime()
    {
        if (fovObj != null) return;

        fovObj = new GameObject("FOV_Runtime");
        fovObj.transform.SetParent(eye ? eye : transform);
        fovObj.transform.localPosition = Vector3.zero;
        fovObj.transform.localRotation = Quaternion.identity;

        fovMF = fovObj.AddComponent<MeshFilter>();
        fovMR = fovObj.AddComponent<MeshRenderer>();

        fovMesh = new Mesh();
        fovMesh.name = "FOV_RuntimeMesh";
        fovMF.mesh = fovMesh;

        if (!fovMaterial)
        {
            fovMaterial = new Material(Shader.Find("Unlit/Color"));
            fovMaterial.color = new Color(0f, 1f, 1f, 0.25f);
        }

        fovMR.material = fovMaterial;
        UpdateFovRuntime();
    }

    void UpdateFovRuntime()
    {
        if (!fovMesh) return;

        int steps = Mathf.Max(6, fovSegments);
        float stepAngle = fovAngle / steps;

        Vector3[] verts = new Vector3[steps + 2];
        int[] tris = new int[steps * 3];

        verts[0] = new Vector3(0f, fovYOffset, 0f);

        for (int i = 0; i <= steps; i++)
        {
            float angle = -fovAngle * 0.5f + stepAngle * i;
            float rad = angle * Mathf.Deg2Rad;

            float x = Mathf.Sin(rad) * detectionRange;
            float z = Mathf.Cos(rad) * detectionRange;

            verts[i + 1] = new Vector3(x, fovYOffset, z);
        }

        int ti = 0;
        for (int i = 0; i < steps; i++)
        {
            tris[ti++] = 0;
            tris[ti++] = i + 1;
            tris[ti++] = i + 2;
        }

        fovMesh.Clear();
        fovMesh.vertices = verts;
        fovMesh.triangles = tris;
        fovMesh.RecalculateNormals();

        if (fovMR && fovMR.material)
        {
            fovMR.material.color = currentState == NPCState.Chase || currentState == NPCState.Attack
                ? new Color(1f, 0f, 0f, 0.35f)
                : new Color(0f, 1f, 1f, 0.25f);
        }
    }

    void OnDrawGizmosSelected()
    {
        Vector3 origin = eye ? eye.position : transform.position + Vector3.up * eyeHeight;
        Vector3 forward = Application.isPlaying ? GetForwardFlat() : transform.forward;

        if (!Application.isPlaying && invertForward)
            forward = -forward;

        forward.y = 0f;
        if (forward.sqrMagnitude > 0.0001f)
            forward.Normalize();

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(origin, detectionRange);

        Gizmos.color = Color.blue;
        Gizmos.DrawLine(origin, origin + forward * detectionRange);

        Vector3 left = Quaternion.Euler(0f, -fovAngle * 0.5f, 0f) * forward;
        Vector3 right = Quaternion.Euler(0f, fovAngle * 0.5f, 0f) * forward;

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(origin, origin + left * detectionRange);
        Gizmos.DrawLine(origin, origin + right * detectionRange);

        if (player)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawLine(origin, player.position + Vector3.up * targetHeight);
        }
    }
}