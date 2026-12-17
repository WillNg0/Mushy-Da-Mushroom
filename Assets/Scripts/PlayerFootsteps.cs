using UnityEngine;

[RequireComponent(typeof(PlayerMovement), typeof(CharacterController))]
public sealed class PlayerFootsteps : MonoBehaviour
{
    private const float MinimumSpeed = 0.15f;
    private const float InitialStepProgress = 0.5f;

    [SerializeField] private AudioClip walkClip;
    [SerializeField, Min(0.1f)] private float walkStepDistance = 2.5f;
    [SerializeField, Min(1f)] private float runCadenceMultiplier = 1f;
    [SerializeField, Range(1f, 2f)] private float runPitch = 1.04f;
    [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.45f;

    private PlayerMovement movement;
    private CharacterController controller;
    private AudioSource footstepAudio;
    private Vector3 previousPosition;
    private float stepProgress;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        controller = GetComponent<CharacterController>();
        if (walkClip != null)
        {
            walkClip.LoadAudioData();
            footstepAudio = gameObject.AddComponent<AudioSource>();
            footstepAudio.playOnAwake = false;
        }
    }

    private void OnEnable()
    {
        previousPosition = transform.position;
        stepProgress = InitialStepProgress;
    }

    private void LateUpdate()
    {
        Vector3 position = transform.position;
        Vector3 displacement = position - previousPosition;
        previousPosition = position;
        displacement.y = 0f;
        float distance = displacement.magnitude;

        if (footstepAudio == null || Time.deltaTime <= 0f || !controller.enabled || !controller.isGrounded
            || !movement.IsMoving || movement.IsJumping || movement.IsCrouching || movement.IsRolling
            || distance <= MinimumSpeed * Time.deltaTime)
        {
            StopFootsteps();
            return;
        }

        bool running = movement.IsRunning;
        float cadence = running ? runCadenceMultiplier : 1f;
        stepProgress += distance * cadence / walkStepDistance;
        if (stepProgress < 1f)
            return;

        stepProgress %= 1f;
        footstepAudio.pitch = running ? runPitch : 1f;
        footstepAudio.PlayOneShot(walkClip, footstepVolume);
    }

    private void OnDisable() => StopFootsteps();

    private void StopFootsteps()
    {
        stepProgress = InitialStepProgress;
        if (footstepAudio != null && footstepAudio.isPlaying)
            footstepAudio.Stop();
    }
}
