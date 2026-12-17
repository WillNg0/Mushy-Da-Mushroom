using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(PlayerMovement), typeof(CharacterController))]
public sealed class PlayerFootsteps : MonoBehaviour
{
    private const float MinimumSpeed = 0.15f;
    private const float InitialStepProgress = 0.5f;

    [SerializeField] private AudioClip walkClip;
    [SerializeField, Min(0.1f)] private float walkStepDistance = 2.5f;
    [SerializeField, Min(0.1f)] private float runCadenceMultiplier = 0.7f;
    [SerializeField, Min(0.1f)] private float crouchStepDistance = 1.3f;
    [SerializeField, Range(1f, 2f)] private float runPitch = 1.02f;
    [SerializeField, Range(0.5f, 1f)] private float crouchPitch = 0.98f;
    [FormerlySerializedAs("footstepVolume")]
    [SerializeField, Range(0f, 1f)] private float walkVolume = 0.28f;
    [SerializeField, Range(0f, 1f)] private float runVolume = 0.27f;
    [SerializeField, Range(0f, 1f)] private float crouchVolume = 0.14f;

    private PlayerMovement movement;
    private CharacterController controller;
    private AudioSource footstepAudio;
    private Vector3 previousPosition;
    private float stepProgress;
    private bool wasCrouching;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        controller = GetComponent<CharacterController>();
        if (walkClip != null)
        {
            walkClip.LoadAudioData();
            footstepAudio = gameObject.AddComponent<AudioSource>();
            footstepAudio.playOnAwake = false;
            footstepAudio.clip = walkClip;
        }
    }

    private void OnEnable()
    {
        previousPosition = transform.position;
        stepProgress = InitialStepProgress;
        wasCrouching = movement.IsCrouching;
    }

    private void LateUpdate()
    {
        Vector3 position = transform.position;
        Vector3 displacement = position - previousPosition;
        previousPosition = position;
        displacement.y = 0f;
        float distance = displacement.magnitude;

        bool crouching = movement.IsCrouching;
        if (crouching != wasCrouching)
        {
            StopFootsteps();
            wasCrouching = crouching;
        }

        if (footstepAudio == null || Time.deltaTime <= 0f || !controller.enabled || !controller.isGrounded
            || !movement.IsMoving || movement.IsJumping || movement.IsRolling
            || distance <= MinimumSpeed * Time.deltaTime)
        {
            StopFootsteps();
            return;
        }

        bool running = movement.IsRunning;
        float cadence = running ? runCadenceMultiplier : 1f;
        float stepDistance = crouching ? crouchStepDistance : walkStepDistance;
        stepProgress += distance * cadence / stepDistance;
        if (stepProgress < 1f)
            return;

        stepProgress %= 1f;
        footstepAudio.pitch = crouching ? crouchPitch : running ? runPitch : 1f;
        footstepAudio.volume = crouching ? crouchVolume : running ? runVolume : walkVolume;
        footstepAudio.Play();
    }

    private void OnDisable() => StopFootsteps();

    private void StopFootsteps()
    {
        stepProgress = InitialStepProgress;
        if (footstepAudio != null && footstepAudio.isPlaying)
            footstepAudio.Stop();
    }
}
