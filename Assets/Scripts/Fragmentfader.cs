using UnityEngine;

public class FragmentFader : MonoBehaviour
{
    float delay;
    float duration;
    float shrinkTo = 1f;
    float timer;
    bool started;
    Vector3 startScale;
    CoconutFragments owner;

    void Awake() { enabled = false; }

    public static void Attach(GameObject go, float lifetime, float fadeDuration, float shrinkTo)
    {
        var f = go.GetComponent<FragmentFader>();
        if (f == null) f = go.AddComponent<FragmentFader>();
        f.Arm(lifetime, fadeDuration, shrinkTo, null);
    }

    public void Arm(float lifetime, float fadeDuration, float shrinkTo, CoconutFragments owner = null)
    {
        this.owner = owner;
        duration = Mathf.Max(0.05f, fadeDuration);
        delay = Mathf.Max(0f, lifetime - duration);
        this.shrinkTo = Mathf.Clamp01(shrinkTo);
        timer = 0f;
        started = false;
        enabled = true;
    }

    void Update()
    {
        timer += Time.deltaTime;
        if (timer < delay) return;

        if (!started)
        {
            started = true;
            startScale = transform.localScale;
        }

        float t = Mathf.Clamp01((timer - delay) / duration);
        transform.localScale = startScale * Mathf.Lerp(1f, shrinkTo, t);

        if (t >= 1f)
        {
            if (owner != null) owner.Recycle(this);
            else Destroy(gameObject);
        }
    }
}