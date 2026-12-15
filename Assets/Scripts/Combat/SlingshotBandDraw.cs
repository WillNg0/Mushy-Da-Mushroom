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
        if (!isActiveAndEnabled || (!held && !normalDrawRequested) || releasingShot || progress < 1f || bandMesh == null
            || !TryGetLaunchPosition(out launchPosition))
        {
            return false;
        }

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
    }

    private void LateUpdate()
    {
        if (upperArm == null || bandMesh == null)
        {
            return;
        }

        bool drawing = (held || normalDrawRequested) && !releasingShot;
        float duration = releaseTime;
        if (releasingShot)
            duration = ShotReleaseTime;
        else if (drawing)
            duration = held ? drawTime : normalDrawTime;
        progress = Mathf.MoveTowards(progress, drawing ? 1f : 0f, Time.deltaTime / duration);
        if (progress <= 0f)
        {
            RestoreBand();
            releasingShot = false;
            return;
        }

        float reach = SmoothPhase(0f, 0.48f);
        float draw = SmoothPhase(0.48f, 1f);
        float contact = SmoothPhase(0.28f, 0.48f);
        Vector3 relaxedBand = slingshot.TransformPoint(BandCenter);
        Vector3 pull = -characterVisual.forward * pullDistance + characterVisual.right * 0.04f
            - characterVisual.up * 0.16f;
        Vector3 target = relaxedBand + pull * draw;

        animatedArm = upperArm.localRotation;
        animatedHand = rightHand.localRotation;
        poseApplied = true;
        rightHand.localRotation = Quaternion.Slerp(animatedHand, AimWrist, reach);

        // The right arm has no elbow joint. Rotate the chain toward the band without changing bone lengths.
        Vector3 palmDirection = rightHand.TransformPoint(RightPalm) - upperArm.position;
        Vector3 inBodySpace = characterVisual.InverseTransformDirection(target - upperArm.position);
        // Draw beside the right shoulder so the short arm does not disappear into the torso.
        inBodySpace.z = Mathf.Max(inBodySpace.z, 0.14f);
        float outward = Mathf.Lerp(0.45f, 0.8f, draw);
        inBodySpace.x = Mathf.Clamp(inBodySpace.x, outward * inBodySpace.z, inBodySpace.z);
        inBodySpace.y = Mathf.Clamp(inBodySpace.y, -0.5f * inBodySpace.z, 0.5f * inBodySpace.z);
        Vector3 targetDirection = characterVisual.TransformDirection(inBodySpace);
        if (palmDirection.sqrMagnitude > 0.000001f && targetDirection.sqrMagnitude > 0.000001f)
        {
            Quaternion reachRotation = Quaternion.FromToRotation(palmDirection, targetDirection) * upperArm.rotation;
            upperArm.rotation = Quaternion.Slerp(upperArm.rotation, reachRotation, reach);
        }

        Vector3 handInBandSpace = slingshot.InverseTransformPoint(rightHand.TransformPoint(RightPalm));
        PoseBand((handInBandSpace - BandCenter) * contact);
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

    private void OnDisable()
    {
        held = false;
        normalDrawRequested = false;
        releasingShot = false;
        progress = 0f;
        RestoreAnimatedArm();
        RestoreBand();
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
