using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

public class MeleeCombat : MonoBehaviour
{
    [System.Serializable]
    private struct SwingProfile
    {
        [Min(0.1f)] public float reach;
        [Range(1f, 180f)] public float angle;
        [Min(0f)] public float knockback;

        public SwingProfile(float reach, float angle, float knockback)
        {
            this.reach = reach;
            this.angle = angle;
            this.knockback = knockback;
        }
    }

    private const float KnockbackDuration = 0.22f;
    private const float TrailDuration = 0.6f;
    private const int TrailSegments = 32;
    private const float AttackBlendDuration = 0.035f;
    private const float ImpactLeadIn = 0.12f;
    private static readonly int TrailProgressId = Shader.PropertyToID("_TrailProgress");

    [SerializeField] private Animator animator;
    [SerializeField] private GameObject machete;
    [SerializeField] private GameObject slingshot;

    [SerializeField] private float comboResetTime = 0.9f;
    [SerializeField] private float attackCooldown = 0.15f;

    [Header("Swing Audio")]
    [SerializeField] private AudioClip swingClip;
    [SerializeField, Min(0f)] private float swingClipStart = 0.08f;
    [SerializeField, Range(0.5f, 2f)] private float swingPitch = 1.12f;
    [SerializeField, Range(0f, 1f)] private float swingVolume = 0.64f;

    [Header("Melee Damage")]
    [SerializeField, Min(1)] private int slashDamage = 20;
    [SerializeField, Min(1)] private int damageIncreasePerStep = 5;
    [SerializeField, Range(0.1f, 0.9f)] private float impactTime = 0.45f;
    [SerializeField, Min(0.01f)] private float maxImpactDelay = 0.08f;
    [SerializeField, Min(0.1f)] private float hitHalfHeight = 0.8f;
    [SerializeField] private SwingProfile slash = new SwingProfile(2.25f, 160f, 1f);
    [SerializeField] private SwingProfile stab = new SwingProfile(2f, 135f, 0.7f);
    [SerializeField] private SwingProfile slashStab = new SwingProfile(2.75f, 180f, 1.6f);
    [SerializeField, Min(0f)] private float knockbackMultiplier = 3f;

    private readonly HashSet<Health> hitEnemies = new HashSet<Health>();
    private PlayerLook playerLook;
    private AudioSource swingAudio;
    private SlingshotUpgrades damageUpgrades;
    private AnimationClip[] attackClips;
    private LineRenderer swingTrail;
    private Material swingTrailMaterial;
    private float trailTimeLeft;

    private bool meleeEquipped;
    private bool attackPlaying;
    private bool queuedAttack;

    private int comboStep;
    private float lastAttackTime;
    private float nextAttackTime;

    [SerializeField] private CharacterController characterController;
    [SerializeField] private float lungeDistance = 0.8f;
    [SerializeField] private float lungeDuration = 0.12f;

    private float lungeTimer;
    private float lungeSpeed;

    private bool attackStateEntered;
    private bool impactResolved;
    private int activeAttackHash;
    private int activeDamage;
    private SwingProfile activeSwing;

    private void Start()
    {
        meleeEquipped = false;

        if (machete != null)
            machete.SetActive(false);
        if (slingshot != null)
            slingshot.SetActive(false);

        if (animator != null)
        {
            animator.SetBool("MeleeEquipped", false);
            if (animator.runtimeAnimatorController != null)
                attackClips = animator.runtimeAnimatorController.animationClips;
        }
        if (characterController == null)
            characterController = GetComponent<CharacterController>();
        playerLook = GetComponent<PlayerLook>();

        if (swingClip != null)
        {
            swingClip.LoadAudioData();
            swingAudio = gameObject.AddComponent<AudioSource>();
            swingAudio.playOnAwake = false;
            swingAudio.clip = swingClip;
        }

        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            damageUpgrades = root.GetComponentInChildren<SlingshotUpgrades>();
            if (damageUpgrades != null)
                break;
        }
    }

    private void Update()
    {
        if (Keyboard.current != null &&
            Keyboard.current.digit1Key.wasPressedThisFrame)
        {
            EquipMelee();
        }

        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame &&
            meleeEquipped)
        {
            TryAttack();
        }

        if (lungeTimer > 0f)
        {
            float step = Mathf.Min(lungeTimer, Time.deltaTime);
            float movement = lungeSpeed * step;
            characterController.Move(transform.forward * movement);
            lungeTimer -= step;
        }

        if (Keyboard.current != null &&
            Keyboard.current.digit2Key.wasPressedThisFrame)
        {
            EquipSlingshot();
        }

        UpdateSwingTrail();
    }

    private void LateUpdate()
    {
        UpdateAttackAnimation();
    }

    private void StartLunge()
    {
        if (characterController == null || !characterController.enabled || lungeDuration <= 0f)
            return;

        lungeTimer = lungeDuration;
        lungeSpeed = lungeDistance / lungeDuration;
    }

    private void EquipMelee()
    {
        if (meleeEquipped || animator == null)
            return;

        meleeEquipped = true;

        if (machete != null)
            machete.SetActive(true);

        if (slingshot != null)
            slingshot.SetActive(false);

        animator.SetBool("MeleeEquipped", true);

        comboStep = 0;
        queuedAttack = false;
    }

    private void EquipSlingshot()
    {
        meleeEquipped = false;

        if (machete != null)
            machete.SetActive(false);

        if (slingshot != null)
            slingshot.SetActive(true);

        if (animator != null)
            animator.SetBool("MeleeEquipped", false);

        comboStep = 0;
        queuedAttack = false;
        attackPlaying = false;
        lungeTimer = 0f;
    }

    private void TryAttack()
    {
        if (attackPlaying)
        {
            queuedAttack = true;
            return;
        }

        if (Time.time < nextAttackTime)
            return;

        if (Time.time - lastAttackTime > comboResetTime)
        {
            comboStep = 0;
        }

        comboStep++;

        if (comboStep > 3)
            comboStep = 1;

        PlayCurrentAttack();
    }

    private void PlayCurrentAttack()
    {
        string attackState;
        switch (comboStep)
        {
            case 2:
                attackState = "Stab";
                activeSwing = stab;
                break;

            case 3:
                attackState = "SlashStab";
                activeSwing = slashStab;
                break;

            default:
                attackState = "Slash";
                activeSwing = slash;
                break;
        }
        activeAttackHash = Animator.StringToHash(animator.GetLayerName(0) + "." + attackState);
        if (!animator.HasState(0, activeAttackHash))
            return;

        attackPlaying = true;
        attackStateEntered = false;
        impactResolved = false;
        activeDamage = slashDamage + (comboStep - 1) * damageIncreasePerStep;
        lastAttackTime = Time.time;
        nextAttackTime = lastAttackTime + attackCooldown;

        StartLunge();
        // Blend from locomotion into the part of the clip just before contact.
        animator.CrossFadeInFixedTime(activeAttackHash, AttackBlendDuration, 0, GetAttackClipOffset(attackState));
    }

    private float GetAttackClipOffset(string attackState)
    {
        if (attackClips != null)
        {
            foreach (AnimationClip clip in attackClips)
            {
                if (clip.name == attackState)
                    return clip.length * Mathf.Max(0f, impactTime - ImpactLeadIn);
            }
        }

        return 0f;
    }

    public void AttackFinished()
    {
        if (!attackPlaying)
            return;

        attackPlaying = false;

        if (queuedAttack)
        {
            queuedAttack = false;

            comboStep++;

            if (comboStep > 3)
                comboStep = 1;

            PlayCurrentAttack();
        }
    }

    private void UpdateAttackAnimation()
    {
        if (!attackPlaying)
            return;

        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);

        if (state.fullPathHash != activeAttackHash && animator.IsInTransition(0))
            state = animator.GetNextAnimatorStateInfo(0);

        if (state.fullPathHash == activeAttackHash)
        {
            if (!attackStateEntered)
            {
                attackStateEntered = true;
                if (swingAudio != null)
                {
                    swingAudio.pitch = swingPitch;
                    swingAudio.volume = swingVolume;
                    swingAudio.Stop();
                    swingAudio.timeSamples = Mathf.Clamp(
                        Mathf.RoundToInt(swingClipStart * swingClip.frequency), 0, swingClip.samples - 1);
                    swingAudio.Play();
                }
            }

            if (!impactResolved &&
                (state.normalizedTime >= impactTime || Time.time - lastAttackTime >= maxImpactDelay))
            {
                impactResolved = true;
                ResolveSwing();
            }
        }
        else if (attackStateEntered)
        {
            AttackFinished();
        }
    }

    private void ResolveSwing()
    {
        Vector3 origin = characterController != null
            ? transform.TransformPoint(characterController.center)
            : transform.position + Vector3.up;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 halfExtents = new Vector3(activeSwing.reach, hitHalfHeight, activeSwing.reach);
        float knockback = activeSwing.knockback * knockbackMultiplier;
        int damage = damageUpgrades != null ? damageUpgrades.ApplyDamageBoost(activeDamage) : activeDamage;

        hitEnemies.Clear();
        foreach (Collider collider in Physics.OverlapBox(origin, halfExtents, Quaternion.identity,
                     Physics.AllLayers, QueryTriggerInteraction.Collide))
        {
            Health enemy = collider.GetComponentInParent<Health>();
            if (!IsEnemy(enemy) || enemy.IsDead || hitEnemies.Contains(enemy))
                continue;

            Bounds bounds = collider.bounds;
            Vector3 direction = Vector3.ProjectOnPlane(bounds.center - origin, Vector3.up);
            if (Vector3.Angle(forward, direction) > activeSwing.angle * 0.5f)
                continue;

            Vector3 target = collider.ClosestPointOnBounds(origin);
            Vector3 offset = Vector3.ProjectOnPlane(target - origin, Vector3.up);
            if (offset.sqrMagnitude > activeSwing.reach * activeSwing.reach || IsSwingBlocked(origin, target))
                continue;

            hitEnemies.Add(enemy);
            DamageEnemy(enemy, bounds, damage);
            if (enemy != null && !enemy.IsDead && knockback > 0f &&
                enemy.TryGetComponent(out NavMeshAgent agent))
            {
                Vector3 pushDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : forward;
                StartCoroutine(PushEnemy(agent, pushDirection, knockback));
            }
        }

        ShowSwingTrail(origin, forward);
    }

    private static bool IsEnemy(Health health)
    {
        return health != null && (health.GetComponent<SlimeEnemy>() != null ||
            health.GetComponent<FlyingEnemy>() != null ||
            health.GetComponent<ChargingMushroom>() != null ||
            health.GetComponent<RockGolem>() != null);
    }

    private bool IsSwingBlocked(Vector3 origin, Vector3 target)
    {
        Vector3 offset = target - origin;
        foreach (RaycastHit hit in Physics.RaycastAll(origin, offset.normalized, offset.magnitude,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!hit.transform.IsChildOf(transform) && !IsEnemy(hit.collider.GetComponentInParent<Health>()))
                return true;
        }

        return false;
    }

    private void DamageEnemy(Health enemy, Bounds hitBounds, int damage)
    {
        enemy.TryGetComponent(out EnemyHealthBar bar);
        Vector3 anchor = hitBounds.center + Vector3.up * (hitBounds.extents.y + 0.25f);
        if (bar != null && bar.TryGetAnchorPosition(out Vector3 barAnchor))
            anchor = barAnchor;

        int priorHealth = enemy.CurrentHealth;
        enemy.TakeDamage(damage);
        int damageDealt = priorHealth - enemy.CurrentHealth;
        if (damageDealt <= 0)
            return;

        if (bar != null)
            bar.ShowAfterSeedHit();
        FloatingDamageNumber.Show(damageDealt, anchor, playerLook);
    }

    private IEnumerator PushEnemy(NavMeshAgent agent, Vector3 direction, float distance)
    {
        float speed = distance / KnockbackDuration;
        while (distance > 0f && agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            float step = Mathf.Min(speed * Time.deltaTime, distance);
            Vector3 position = agent.nextPosition;
            if (agent.Raycast(position + direction * step, out NavMeshHit edge))
                step = Mathf.Min(step, Mathf.Max(0f, edge.distance - 0.02f));

            float radius = Mathf.Max(0.05f, agent.radius);
            Vector3 castOrigin = position + Vector3.up * (agent.baseOffset + Mathf.Max(radius, agent.height * 0.5f));
            foreach (RaycastHit hit in Physics.SphereCastAll(castOrigin, radius, direction, step,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance > 0f && !hit.transform.IsChildOf(transform) &&
                    !IsEnemy(hit.collider.GetComponentInParent<Health>()))
                    step = Mathf.Min(step, Mathf.Max(0f, hit.distance - 0.02f));
            }

            if (step > 0f)
                agent.Move(direction * step);
            distance -= speed * Time.deltaTime;
            yield return null;
        }
    }

    private void ShowSwingTrail(Vector3 origin, Vector3 forward)
    {
        if (swingTrail == null)
        {
            Shader shader = Resources.Load<Shader>("MushyMeleeSwingTrail");
            if (shader == null)
                return;

            GameObject trailObject = new GameObject("Melee Swing Trail");
            trailObject.transform.SetParent(transform, false);
            swingTrail = trailObject.AddComponent<LineRenderer>();
            swingTrailMaterial = new Material(shader);
            swingTrail.sharedMaterial = swingTrailMaterial;
            swingTrail.positionCount = TrailSegments + 1;
            swingTrail.useWorldSpace = true;
            swingTrail.numCapVertices = 4;
            swingTrail.alignment = LineAlignment.View;
            swingTrail.textureMode = LineTextureMode.Stretch;
            swingTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            swingTrail.receiveShadows = false;
        }

        for (int i = 0; i <= TrailSegments; i++)
        {
            // The shader follows the line's UVs from the player's right edge to the left.
            float angle = Mathf.Lerp(activeSwing.angle * 0.5f, -activeSwing.angle * 0.5f, i / (float)TrailSegments);
            Vector3 offset = Quaternion.AngleAxis(angle, Vector3.up) * forward * activeSwing.reach;
            swingTrail.SetPosition(i, origin + offset);
        }

        trailTimeLeft = TrailDuration;
        swingTrailMaterial.SetFloat(TrailProgressId, 0f);
        swingTrail.widthMultiplier = activeSwing.reach * 0.14f;
        swingTrail.enabled = true;
    }

    private void UpdateSwingTrail()
    {
        if (swingTrail == null || !swingTrail.enabled)
            return;

        trailTimeLeft -= Time.deltaTime;
        float progress = 1f - Mathf.Clamp01(trailTimeLeft / TrailDuration);
        swingTrailMaterial.SetFloat(TrailProgressId, progress);
        swingTrail.enabled = trailTimeLeft > 0f;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        attackPlaying = false;
        queuedAttack = false;
        lungeTimer = 0f;
        if (swingTrail != null)
            swingTrail.enabled = false;
    }

    private void OnDestroy()
    {
        if (swingTrail != null)
            Destroy(swingTrail.gameObject);
        if (swingTrailMaterial != null)
            Destroy(swingTrailMaterial);
    }
}
