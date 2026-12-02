using UnityEngine;

public class CoconutFragments : MonoBehaviour
{
    [Tooltip("YA NO SE USA: los pedazos son hijos del prefab del coco (cada uno con FragmentFader).")]
    public GameObject[] fragmentPrefabs;

    [Header("Rotura")]
    public float pushForce = 0.9f;
    public float spreadForce = 0.35f;
    public float upForce = 0.15f;
    public float torque = 1.2f;
    public float gravity = 12f;
    [Range(0f, 1f)] public float randomness = 0.2f;

    [Header("Vida de los pedazos")]
    public float lifetime = 3f;
    public float fadeDuration = 1.2f;
    [Range(0f, 1f)] public float shrinkTo = 0.6f;

    [Header("Optimizacion")]
    [Tooltip("Capa para los pedazos. Crea la capa 'Fragments' en Tags & Layers y en Edit > Project Settings > Physics apaga Fragments x Fragments en la Layer Collision Matrix. Vacio = no cambia la capa.")]
    public string fragmentLayerName = "Fragments";

    const float PieceLinearDrag = 0.5f;
    const float PieceAngularDrag = 1.5f;
    const float TorqueNoise = 0.25f;
    const float MinSideOffset = 0.01f;

    class Piece
    {
        public FragmentFader fader;
        public Transform tr;
        public Rigidbody rb;
        public ConstantForce cf;
        public Collider[] cols;
        public Renderer[] rends;
        public Transform parent;
        public Vector3 localPos;
        public Quaternion localRot;
        public Vector3 localScale;
        public bool detached;
    }

    Piece[] pieces = new Piece[0];
    FragmentFader[] childPieces = new FragmentFader[0];
    bool anyDetached;

    public FragmentFader[] ChildPieces => childPieces;
    public float Lifetime => lifetime;

    public void Init()
    {
        int layer = string.IsNullOrEmpty(fragmentLayerName) ? -1 : LayerMask.NameToLayer(fragmentLayerName);

        childPieces = GetComponentsInChildren<FragmentFader>(true);
        pieces = new Piece[childPieces.Length];

        for (int i = 0; i < childPieces.Length; i++)
        {
            FragmentFader f = childPieces[i];
            f.enabled = false;

            var p = new Piece();
            p.fader = f;
            p.tr = f.transform;
            p.parent = p.tr.parent;
            p.localPos = p.tr.localPosition;
            p.localRot = p.tr.localRotation;
            p.localScale = p.tr.localScale;

            var rends = new System.Collections.Generic.List<Renderer>();
            foreach (var r in f.GetComponentsInChildren<Renderer>(true))
                if (!(r is ParticleSystemRenderer)) rends.Add(r);
            p.rends = rends.ToArray();

            p.cols = f.GetComponentsInChildren<Collider>(true);
            if (p.cols.Length == 0) p.cols = new Collider[] { f.gameObject.AddComponent<BoxCollider>() };

            p.rb = f.GetComponent<Rigidbody>();
            if (p.rb == null) p.rb = f.gameObject.AddComponent<Rigidbody>();
            p.rb.useGravity = true;
            p.rb.linearDamping = PieceLinearDrag;
            p.rb.angularDamping = PieceAngularDrag;
            p.rb.maxDepenetrationVelocity = 1f;

            p.cf = f.GetComponent<ConstantForce>();
            if (p.cf == null) p.cf = f.gameObject.AddComponent<ConstantForce>();
            p.cf.force = Vector3.down * p.rb.mass * gravity;

            if (layer >= 0)
                foreach (var t in f.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;

            SetPieceActive(p, false);
            pieces[i] = p;
        }
    }

    public bool Break(Vector3 hitFrom, float sizeRatio)
    {
        if (pieces.Length == 0) return false;

        if (anyDetached) RecycleAll();

        GetSlashBasis(hitFrom, out Vector3 slashDir, out Vector3 side);
        foreach (var p in pieces)
            if (p != null && p.tr != null) Launch(p, slashDir, side);

        anyDetached = true;
        return true;
    }

    public void Recycle(FragmentFader f)
    {
        for (int i = 0; i < pieces.Length; i++)
            if (pieces[i] != null && pieces[i].fader == f) { RecyclePiece(pieces[i]); return; }
    }

    public void RecycleAll()
    {
        for (int i = 0; i < pieces.Length; i++)
            if (pieces[i] != null) RecyclePiece(pieces[i]);
        anyDetached = false;
    }

    void RecyclePiece(Piece p)
    {
        if (!p.detached || p.tr == null) return;
        p.detached = false;

        p.fader.enabled = false;
        p.rb.linearVelocity = Vector3.zero;
        p.rb.angularVelocity = Vector3.zero;
        SetPieceActive(p, false);

        p.tr.SetParent(p.parent, false);
        p.tr.localPosition = p.localPos;
        p.tr.localRotation = p.localRot;
        p.tr.localScale = p.localScale;
    }

    void SetPieceActive(Piece p, bool on)
    {
        foreach (var r in p.rends) if (r != null) r.enabled = on;
        foreach (var c in p.cols) if (c != null) c.enabled = on;
        p.cf.enabled = on;
        p.rb.isKinematic = !on;
    }

    void Launch(Piece p, Vector3 slashDir, Vector3 side)
    {
        Transform t = p.tr;
        t.SetParent(null, true);
        p.detached = true;

        SetPieceActive(p, true);

        Vector3 off = t.position - transform.position;
        off.y = 0f;
        float sd = Vector3.Dot(off, side);
        float sign = Mathf.Abs(sd) > MinSideOffset ? Mathf.Sign(sd) : (Random.value < 0.5f ? -1f : 1f);

        float k = 1f + Random.Range(-randomness, randomness);
        Vector3 v = slashDir * pushForce + side * sign * spreadForce + Vector3.up * upForce;
        p.rb.AddForce(v * k, ForceMode.VelocityChange);
        p.rb.AddTorque(side * (torque * k) + Random.insideUnitSphere * (torque * TorqueNoise), ForceMode.VelocityChange);

        p.fader.Arm(lifetime, fadeDuration, shrinkTo, this);
    }

    void GetSlashBasis(Vector3 hitFrom, out Vector3 slashDir, out Vector3 side)
    {
        slashDir = transform.position - hitFrom;
        slashDir.y = 0f;
        if (slashDir.sqrMagnitude < 0.0001f)
        {
            Vector2 r = Random.insideUnitCircle.normalized;
            slashDir = new Vector3(r.x, 0f, r.y);
        }
        slashDir.Normalize();
        side = Vector3.Cross(Vector3.up, slashDir);
    }

    void OnDestroy()
    {
        foreach (var p in pieces)
            if (p != null && p.detached && p.tr != null) Destroy(p.tr.gameObject);
    }
}