using UnityEngine;

[RequireComponent(typeof(PlayerMovement), typeof(CharacterController))]
public sealed class PlayerJumpAudio : MonoBehaviour
{
    [SerializeField] private AudioClip jumpClip;
    [SerializeField, Range(0f, 1f)] private float jumpVolume = 0.42f;
    [SerializeField, Range(0.5f, 2f)] private float jumpPitch = 1f;

    [SerializeField] private AudioClip landClip;
    [SerializeField, Range(0f, 1f)] private float landVolume = 0.38f;
    [SerializeField, Range(0f, 1f)] private float rollLandingVolume = 0.24f;
    [SerializeField, Range(0.5f, 2f)] private float landPitch = 1f;
    [SerializeField, Min(0f)] private float minimumFallDistance = 0.45f;

    private PlayerMovement movement;
    private CharacterController controller;
    private AudioSource airborneAudio;
    private bool hasTouchedGround;
    private bool wasGrounded;
    private bool jumped;
    private bool rollLandingPending;
    private float airbornePeak;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        controller = GetComponent<CharacterController>();
        jumpClip?.LoadAudioData();
        landClip?.LoadAudioData();
        airborneAudio = gameObject.AddComponent<AudioSource>();
        airborneAudio.playOnAwake = false;
    }

    private void OnEnable()
    {
        ResetTracking();
        movement.Jumped += OnJumped;
        movement.RollEnded += OnRollEnded;
    }

    private void OnDisable()
    {
        movement.Jumped -= OnJumped;
        movement.RollEnded -= OnRollEnded;
        airborneAudio.Stop();
    }

    private void OnJumped()
    {
        jumped = true;
        PlayCue(jumpClip, jumpVolume, jumpPitch);
    }

    private void OnRollEnded() => rollLandingPending = true;

    private void LateUpdate()
    {
        if (!controller.enabled)
        {
            ResetTracking();
            return;
        }
        if (Time.deltaTime <= 0f)
            return;

        float height = transform.position.y;
        // A bounce can leave the controller reporting contact just as upward motion starts.
        bool grounded = controller.isGrounded && movement.VerticalSpeed <= 0f;
        if (grounded)
        {
            if (rollLandingPending)
            {
                rollLandingPending = false;
                PlayCue(landClip, rollLandingVolume, landPitch);
            }
            else if (!movement.IsRolling && hasTouchedGround && !wasGrounded
                && (jumped || airbornePeak - height >= minimumFallDistance))
                PlayCue(landClip, landVolume, landPitch);

            hasTouchedGround = true;
            jumped = false;
            airbornePeak = height;
        }
        else
        {
            airbornePeak = Mathf.Max(airbornePeak, height);
        }

        wasGrounded = grounded;
    }

    private void ResetTracking()
    {
        hasTouchedGround = controller.isGrounded;
        wasGrounded = hasTouchedGround;
        jumped = false;
        rollLandingPending = false;
        airbornePeak = transform.position.y;
    }

    private void PlayCue(AudioClip clip, float volume, float pitch)
    {
        if (clip == null)
            return;

        airborneAudio.pitch = pitch;
        airborneAudio.PlayOneShot(clip, volume);
    }
}
