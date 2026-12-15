using UnityEngine;

// Apply the held stance before the right arm reaches for the band.
[DefaultExecutionOrder(50)]
public sealed class MushyHeldAimPose : MonoBehaviour
{
    // Midpoint of the FBX source range 474–516. The authored torso yaw is omitted
    // so the pose can follow gameplay facing without turning the whole character.
    private static readonly Quaternion TorsoTilt = Quaternion.Euler(2.62f, 0f, -7.96f);
    private static readonly Quaternion AimHead = new Quaternion(0.076742f, -0.132066f, 0.007188f, 0.988240f).normalized;

    [SerializeField] private Transform characterVisual;
    [SerializeField, Range(0f, 1f)] private float poseStrength = 0.75f;
    [SerializeField, Min(0.05f)] private float blendTime = 0.2f;

    private Transform spine, head;
    private Quaternion neutralSpineInBody;
    private Quaternion animatedSpine, animatedHead;
    private bool held, poseApplied;
    private float blend;

    private void Awake()
    {
        if (characterVisual == null)
        {
            return;
        }

        spine = characterVisual.Find("Armature/spine.001");
        if (spine == null)
        {
            return;
        }

        head = spine.Find("head.001");
        neutralSpineInBody = Quaternion.Inverse(characterVisual.rotation) * spine.rotation;
    }

    public void SetHeld(bool value)
    {
        held = value;
    }

    private void Update()
    {
        RestoreAnimation();
    }

    private void LateUpdate()
    {
        if (spine == null || head == null)
        {
            return;
        }

        blend = Mathf.MoveTowards(blend, held ? 1f : 0f, Time.deltaTime / blendTime);
        float weight = poseStrength * Mathf.SmoothStep(0f, 1f, blend);
        if (weight <= 0f)
        {
            return;
        }

        animatedSpine = spine.localRotation;
        animatedHead = head.localRotation;
        poseApplied = true;

        Quaternion heldSpine = characterVisual.rotation * TorsoTilt * neutralSpineInBody;
        spine.rotation = Quaternion.Slerp(spine.rotation, heldSpine, weight);
        head.localRotation = Quaternion.Slerp(animatedHead, AimHead, weight);
    }

    private void OnDisable()
    {
        held = false;
        blend = 0f;
        RestoreAnimation();
    }

    private void RestoreAnimation()
    {
        if (!poseApplied)
        {
            return;
        }

        poseApplied = false;
        if (spine != null) spine.localRotation = animatedSpine;
        if (head != null) head.localRotation = animatedHead;
    }
}
