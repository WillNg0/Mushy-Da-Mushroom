using UnityEngine;

// Layer a right-arm pose after Mecanim. The left hand continues to carry the existing grip.
[DefaultExecutionOrder(100)]
public sealed class SlingshotBandDraw : MonoBehaviour
{
    private const int ElasticSubmesh = 2;
    private const float ShotReleaseTime = 0.08f;
    private static readonly Vector3 BandCenter = new Vector3(0f, -0.235f, 2.15f);
    private static readonly Vector3 RightPalm = new Vector3(0.000057f, 0.000812f, 0.000002f);
    // Right wrist orientation sampled at frame 474 of Mushy's source take.
    private static readonly Quaternion AimWrist = Quaternion.Normalize(new Quaternion(-0.2572f, 0.4572f, -0.0299f, 0.8509f));

    [SerializeField] private Transform characterVisual;
    [SerializeField] private Transform rightHand;
    [SerializeField] private Transform slingshot;
    [SerializeField, Min(0.1f)] private float drawTime = 0.45f;
    [SerializeField, Min(0.1f)] private float normalDrawTime = 0.30f;
    [SerializeField, Min(0.1f)] private float releaseTime = 0.22f;
    [SerializeField, Min(0f)] private float pullDistance = 0.22f;

    [Header("Animation Settings")]

    [SerializeField]
    private bool useImportedAimAnimation = true;

    [Header("Charge Animation")]

    [SerializeField, Range(0f, 1f)]
    private float chargeArmStrength = 1f;

    [SerializeField, Min(0.01f)]
    private float chargeRecoveryTime = 0.18f;

    private SlingshotFire slingshotFire;

    private float visualCharge;
    private float releaseStartCharge;

    [Header("Drawback Direction")]

    [SerializeField, Min(0f)]
    private float drawbackDistance = 0.25f;

    [SerializeField, Min(0f)]
    private float drawbackDownOffset = 0.16f;

    [SerializeField]
    private float drawbackSideOffset = 0.08f;

    [Header("Left Arm Adjustment")]

    [SerializeField] private Transform leftArm;

    [SerializeField, Range(0f, 45f)]
    private float leftArmLowerAngle = 30f;

    [SerializeField, Range(-30f, 30f)]
    private float leftArmSideAngle = -20f;

    private Quaternion animatedLeftArm;
    private bool leftArmPoseApplied;

    private Transform upperArm;
    private MeshFilter meshFilter;
    private Mesh sourceMesh;
    private Mesh bandMesh;
    private Vector3[] restVertices;
    private Vector3[] posedVertices;
    private float[] drawWeights;
    private int[] bandVertices;
    private Quaternion animatedArm;
    private Quaternion animatedHand;
    private bool poseApplied;
    private bool bandDeformed;
    private bool held;
    private bool normalDrawRequested;
    private bool releasingShot;
    private float progress;

    private void Awake()
    {
        slingshotFire = GetComponent<SlingshotFire>();

        if (rightHand == null || slingshot == null || characterVisual == null)
        {
            return;
        }

        upperArm = rightHand.parent;
        meshFilter = slingshot.GetComponent<MeshFilter>();
        if (meshFilter == null)
        {
            return;
        }

        sourceMesh = meshFilter.sharedMesh;
        if (sourceMesh == null || !sourceMesh.isReadable || sourceMesh.subMeshCount <= ElasticSubmesh)
        {
            return;
        }

        restVertices = sourceMesh.vertices;
        posedVertices = (Vector3[])restVertices.Clone();
        drawWeights = new float[restVertices.Length];
        foreach (int index in sourceMesh.GetIndices(ElasticSubmesh))
        {
            drawWeights[index] = 1f - Mathf.InverseLerp(0.28f, 0.61f, Mathf.Abs(restVertices[index].x));
        }

        // The pouch shares the body material, so select its vertices by their location between the bands.
        foreach (int index in sourceMesh.GetIndices(0))
        {
            Vector3 vertex = restVertices[index];
            if (Mathf.Abs(vertex.x) < 0.34f && vertex.z >= 1.85f)
            {
                drawWeights[index] = 1f;
            }
        }

        var movingVertices = new System.Collections.Generic.List<int>();
        for (int i = 0; i < restVertices.Length; ++i)
        {
            if (drawWeights[i] > 0f)
            {
                movingVertices.Add(i);
            }
        }
        bandVertices = movingVertices.ToArray();

        bandMesh = Instantiate(sourceMesh);
        bandMesh.name = "Slingshot Band (Runtime)";
        bandMesh.MarkDynamic();
        meshFilter.sharedMesh = bandMesh;
    }

    public void SetHeld(bool isHeld)
    {
        held = isHeld;
    }

    public bool TryStartNormalDraw()
    {
        normalDrawRequested = isActiveAndEnabled && upperArm != null && bandMesh != null && slingshot != null;
        return normalDrawRequested;
    }

    public void CancelNormalDraw()
    {
        normalDrawRequested = false;
    }

    public bool TryReleaseShot(out Vector3 launchPosition)
    {
        launchPosition = default;

        if (!isActiveAndEnabled ||
            !held ||
            releasingShot ||
            bandMesh == null ||
            !TryGetLaunchPosition(out launchPosition))
        {
            return false;
        }

        releaseStartCharge = visualCharge;
        releasingShot = true;

        return true;
    }

    public bool TryGetLaunchPosition(out Vector3 launchPosition)
    {
        // Both shot modes leave from the relaxed center between the forks.
        launchPosition = slingshot != null ? slingshot.TransformPoint(BandCenter) : default;
        return slingshot != null;
    }

    private void Update()
    {
        RestoreAnimatedArm();
        RestoreLeftArmPose();
    }

    private void LateUpdate()
    {
        if (upperArm == null ||
            bandMesh == null ||
            slingshotFire == null)
        {
            return;
        }

        // Smoothly enter or exit the ADS stance.
        progress = Mathf.MoveTowards(
            progress,
            held ? 1f : 0f,
            Time.deltaTime / (held ? drawTime : releaseTime)
        );

        // Determine the visual drawback.
        if (releasingShot)
        {
            visualCharge = Mathf.MoveTowards(
                visualCharge,
                0f,
                Time.deltaTime *
                Mathf.Max(releaseStartCharge, 0.01f) /
                ShotReleaseTime
            );

            if (visualCharge <= 0f)
            {
                releasingShot = false;
            }
        }
        else if (held &&
                 (slingshotFire.IsCharging ||
                  slingshotFire.IsShotQueued))
        {
            visualCharge = slingshotFire.BandChargePercent;
        }
        else
        {
            visualCharge = Mathf.MoveTowards(
                visualCharge,
                0f,
                Time.deltaTime / chargeRecoveryTime
            );
        }

        if (progress <= 0f && visualCharge <= 0f)
        {
            RestoreBand();
            return;
        }

        ApplyLeftArmPose();

        // Use the imported animation as the starting pose.
        animatedArm = upperArm.localRotation;
        animatedHand = rightHand.localRotation;

        poseApplied = true;

        float charge = Mathf.Clamp01(visualCharge);

        // Start from the hand's original FBX animation position.
        Vector3 animatedPalm =
            rightHand.TransformPoint(RightPalm);

        // Pull backward, downward, and slightly outward.
        Vector3 drawbackOffset =
            -characterVisual.forward * drawbackDistance
            - characterVisual.up * drawbackDownOffset
            + characterVisual.right * drawbackSideOffset;

        // Increase drawback according to shot power.
        Vector3 target =
            animatedPalm + drawbackOffset * charge;

        Vector3 palmDirection =
            animatedPalm - upperArm.position;

        Vector3 targetDirection =
            target - upperArm.position;

        if (charge > 0f &&
            palmDirection.sqrMagnitude > 0.000001f &&
            targetDirection.sqrMagnitude > 0.000001f)
        {
            Quaternion reachRotation =
                Quaternion.FromToRotation(
                    palmDirection,
                    targetDirection
                ) * upperArm.rotation;

            upperArm.rotation = Quaternion.Slerp(
                upperArm.rotation,
                reachRotation,
                chargeArmStrength
            );
        }

        // Stretch the elastic band toward the animated hand.
        Vector3 handInBandSpace =
            slingshot.InverseTransformPoint(
                rightHand.TransformPoint(RightPalm)
            );

        float gripWeight = Mathf.SmoothStep(
            0f,
            1f,
            Mathf.Clamp01(charge * 5f)
        );

        PoseBand(
            (handInBandSpace - BandCenter) * gripWeight
        );
    }

    private void ApplyLeftArmPose()
    {
        if (leftArm == null || progress <= 0f)
            return;

        animatedLeftArm = leftArm.localRotation;
        leftArmPoseApplied = true;

        float weight = Mathf.SmoothStep(
            0f,
            1f,
            progress
        );

        Quaternion adjustment =
            Quaternion.AngleAxis(
                leftArmLowerAngle * weight,
                characterVisual.right
            )
            *
            Quaternion.AngleAxis(
                leftArmSideAngle * weight,
                characterVisual.forward
            );

        leftArm.rotation =
            adjustment * leftArm.rotation;
    }

    private float SmoothPhase(float start, float end)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, progress));
    }

    private void PoseBand(Vector3 pull)
    {
        foreach (int index in bandVertices)
        {
            posedVertices[index] = restVertices[index] + pull * drawWeights[index];
        }
        bandMesh.vertices = posedVertices;
        bandMesh.RecalculateBounds();
        bandDeformed = true;
    }

    private void RestoreBand()
    {
        if (bandDeformed && bandMesh != null)
        {
            PoseBand(Vector3.zero);
            bandDeformed = false;
        }
    }

    private void RestoreAnimatedArm()
    {
        if (!poseApplied)
        {
            return;
        }
        poseApplied = false;
        if (upperArm != null && rightHand != null)
        {
            upperArm.localRotation = animatedArm;
            rightHand.localRotation = animatedHand;
        }
    }

    private void RestoreLeftArmPose()
    {
        if (!leftArmPoseApplied)
            return;

        leftArmPoseApplied = false;

        if (leftArm != null)
        {
            leftArm.localRotation = animatedLeftArm;
        }
    }

    private void OnDisable()
    {
        held = false;
        normalDrawRequested = false;
        releasingShot = false;
        progress = 0f;
        RestoreAnimatedArm();
        RestoreBand();
        visualCharge = 0f;
        releaseStartCharge = 0f;
        RestoreLeftArmPose();
    }

    private void OnDestroy()
    {
        if (meshFilter != null && meshFilter.sharedMesh == bandMesh)
        {
            meshFilter.sharedMesh = sourceMesh;
        }
        if (bandMesh != null)
        {
            Destroy(bandMesh);
        }
    }
}
