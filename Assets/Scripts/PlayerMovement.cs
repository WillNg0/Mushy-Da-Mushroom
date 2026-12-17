using UnityEngine;
using System.Collections.Generic;

public class PlayerMovement : MonoBehaviour
{
    private const float GroundedVerticalSpeed = -2f;
    private const float MinimumBounceNormal = 0.7f;

    [Header("Movement")]
    public float walkSpeed = 5f;
    public float runSpeed = 8f;
    [SerializeField] private float crouchSpeed = 2f;
    public float gravity = -9.8f;
    public float jumpHeight = 0.67f;

    [Header("ADS Movement")]
    [SerializeField, Min(0.1f)]
    private float aimMoveSpeed = 3f;

    private bool isAiming;

    public bool IsAiming => isAiming;

    [Header("Dodge Roll")]
    [SerializeField] private float rollSpeed = 6.5f;
    [SerializeField] private float rollDuration = 0.8f;
    [SerializeField] private Animator rollAnimator;
    [SerializeField]
    private AnimationCurve rollSpeedCurve =
    new AnimationCurve(
        new Keyframe(0f, 1.4f),
        new Keyframe(0.3f, 1.25f),
        new Keyframe(0.7f, 0.85f),
        new Keyframe(0.9f, 0.45f),
        new Keyframe(1f, 0f)
    );

    private Vector3 lockedRollDirection;
    private float rollTimeRemaining;
    public bool IsRolling { get; private set; }

    [Header("Movement Smoothing")]
    [SerializeField] private float acceleration = 12f;

    private Vector3 currentMoveDirection;

    [Header("Visual")]
    [SerializeField] private Transform characterVisual;

    [Header("Rotation")]
    [SerializeField] private float rotationSpeed = 540f;

    [Header("Camera")]
    [SerializeField] private Transform cameraTransform;

    private CharacterController controller;
    private PlayerStamina stamina;
    private Vector3 playerVelocity;

    private bool isGrounded;
    private bool landingFromAbove;
    private bool isRunning;
    private bool isMoving;
    private bool crouchHeld;

    private readonly Dictionary<Object, float> speedModifiers =
        new Dictionary<Object, float>();

    // Exposed for Animator
    public bool IsGrounded => isGrounded;
    public bool IsRunning => isRunning && !IsCrouching && !IsRolling && !isAiming;
    public bool IsMoving => isMoving;
    public bool IsJumping { get; private set; }
    public bool WasLaunched { get; private set; }
    public bool IsCrouching => crouchHeld && isGrounded && !IsRolling;

    public float VerticalSpeed => playerVelocity.y;

    public event System.Action Jumped;
    public event System.Action RollEnded;

    public float CurrentSpeedMultiplier
    {
        get
        {
            float multiplier = 1f;

            foreach (KeyValuePair<Object, float> modifier in speedModifiers)
            {
                if (modifier.Key != null)
                {
                    multiplier = Mathf.Min(multiplier, modifier.Value);
                }
            }

            return multiplier;
        }
    }

    private void Start()
    {
        controller = GetComponent<CharacterController>();
        stamina = GetComponent<PlayerStamina>();

        if (rollAnimator == null)
            rollAnimator = GetComponentInChildren<Animator>(true);

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
    }

    private void Update()
    {
        isGrounded = controller.isGrounded;

        if (isGrounded && playerVelocity.y <= 0f)
        {
            IsJumping = false;
        }
    }

    public void TryRoll(Vector2 input)
    {
        if (controller == null || !controller.enabled || IsRolling || !controller.isGrounded)
            return;

        if (input.sqrMagnitude <= 0.01f)
            return;

        Vector3 direction = GetCameraRelativeDirection(input);
        if (direction.sqrMagnitude <= 0.01f)
            return;

        if (stamina != null && !stamina.TrySpendRoll())
            return;

        lockedRollDirection = direction.normalized;
        rollTimeRemaining = Mathf.Max(0.05f, rollDuration);
        currentMoveDirection = Vector3.zero; 
        isMoving = false;
        IsRolling = true;

        if (characterVisual != null)
            characterVisual.rotation = Quaternion.LookRotation(lockedRollDirection);

        if (rollAnimator != null)
            rollAnimator.SetBool("isRolling", true);
    }

    private Vector3 GetCameraRelativeDirection(Vector2 input)
    {
        Vector3 direction;
        if (cameraTransform != null)
        {
            Vector3 forward = cameraTransform.forward;
            Vector3 right = cameraTransform.right;
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();
            direction = forward * input.y + right * input.x;
        }
        else
        {
            direction = new Vector3(input.x, 0f, input.y);
        }

        if (direction.sqrMagnitude > 1f)
            direction.Normalize();

        return direction;
    }

    private void EndRoll()
    {
        IsRolling = false;
        rollTimeRemaining = 0f;
        lockedRollDirection = Vector3.zero;
        if (rollAnimator != null)
            rollAnimator.SetBool("isRolling", false);

        RollEnded?.Invoke();
    }

    public void ProcessMove(Vector2 input)
    {
        if (controller == null || !controller.enabled)
            return;

        landingFromAbove =
            !controller.isGrounded && playerVelocity.y <= 0f;

        if (IsRolling)
        {
            isMoving = false;

            // Calculate progress through roll (0 = start, 1 = end).
            float rollProgress = 1f -
                (rollTimeRemaining / Mathf.Max(0.05f, rollDuration));

            rollProgress = Mathf.Clamp01(rollProgress);

            // Get speed multiplier from animation curve.
            float speedMultiplier =
                Mathf.Max(0f, rollSpeedCurve.Evaluate(rollProgress));

            // Apply varying roll speed.
            float currentRollSpeed = rollSpeed * speedMultiplier;

            float step = Mathf.Min(Time.deltaTime, rollTimeRemaining);

            controller.Move(
                lockedRollDirection *
                currentRollSpeed *
                CurrentSpeedMultiplier *
                step
            );

            rollTimeRemaining -= Time.deltaTime;

            if (rollTimeRemaining <= 0f)
                EndRoll();
        }
        else
        {
            isMoving = input.sqrMagnitude > 0.01f;
            Vector3 moveDirection = GetCameraRelativeDirection(input);

            // Consume stamina while sprinting.
            if (isMoving && IsRunning && stamina != null)
            {
                stamina.SpendSprint(Time.deltaTime);

                if (stamina.Current <= 0f)
                    isRunning = false;
            }

            // Preserve ADS rotation and normal movement rotation.
            if (characterVisual != null)
            {
                Vector3 facingDirection = moveDirection;

                // During ADS, face the camera's aiming direction
                // instead of the movement direction.
                if (isAiming && cameraTransform != null)
                {
                    facingDirection = cameraTransform.forward;
                    facingDirection.y = 0f;
                    facingDirection.Normalize();
                }

                if (facingDirection.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRotation =
                        Quaternion.LookRotation(facingDirection);

                    characterVisual.rotation =
                        Quaternion.RotateTowards(
                            characterVisual.rotation,
                            targetRotation,
                            rotationSpeed * Time.deltaTime
                        );
                }
            }

            float currentSpeed =
                IsCrouching ? crouchSpeed :
                isAiming ? aimMoveSpeed :
                IsRunning ? runSpeed :
                walkSpeed;

            currentMoveDirection = Vector3.Lerp(
                currentMoveDirection,
                moveDirection,
                acceleration * Time.deltaTime
            );

            controller.Move(
                currentMoveDirection * currentSpeed *
                CurrentSpeedMultiplier * Time.deltaTime
            );
        }

        // Gravity always continues, including while rolling and after launches.
        playerVelocity.y += gravity * Time.deltaTime;

        if (isGrounded && playerVelocity.y < 0f)
            playerVelocity.y = GroundedVerticalSpeed;

        controller.Move(playerVelocity * Time.deltaTime);
    }

    public void SetRunning(bool running)
    {
        isRunning = running && (stamina == null || stamina.CanStartSprint);
    }

    public void SetCrouching(bool crouching)
    {
        crouchHeld = crouching;
    }

    public void SetAiming(bool aiming)
    {
        isAiming = aiming;
    }

    public void Jump()
    {
        if (isGrounded)
        {
            playerVelocity.y =
                Mathf.Sqrt(jumpHeight * -3.0f * gravity);

            IsJumping = true;
            Jumped?.Invoke();
        }
    }

    // Required by BounceMushroom
    public void Launch(float verticalSpeed)
    {
        playerVelocity.y = verticalSpeed;
        isGrounded = false;
        landingFromAbove = false;

        IsJumping = true;
        WasLaunched = true;
    }

    public void ClearLaunch()
    {
        WasLaunched = false;
    }

    // Required by SporeVent
    public void SetSpeedModifier(
        Object source,
        float multiplier)
    {
        if (source != null)
        {
            speedModifiers[source] =
                Mathf.Clamp(multiplier, 0.1f, 1f);
        }
    }

    // Required by SporeVent
    public void RemoveSpeedModifier(Object source)
    {
        if (source != null)
        {
            speedModifiers.Remove(source);
        }
    }

    private void OnControllerColliderHit(
        ControllerColliderHit hit)
    {
        if (!landingFromAbove ||
            playerVelocity.y > 0 ||
            hit.normal.y < MinimumBounceNormal)
        {
            return;
        }

        BounceMushroom mushroom =
            hit.collider.GetComponentInParent<BounceMushroom>();

        if (mushroom != null)
        {
            mushroom.TryBounce(this);
        }
    }

    private void OnDisable()
    {
        speedModifiers.Clear();
    }
}
