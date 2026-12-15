using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class EssenceFallBottomEffect : MonoBehaviour
{
    [SerializeField] private GameObject BottomObject;
    [SerializeField] private GameObject BottomPlayerObject;
    [SerializeField, Min(0f)] private float transitionDuration = 0.22f;

    // Match the widths of the two liquid meshes at the swap. Drawing both together
    // would make them compete in the liquid depth pass.
    private const float BottomWidthAtSwap = 1.08f;
    private const float PlayerWidthAtSwap = 0.91f;

    private Vector3 bottomScale;
    private Vector3 bottomPlayerScale;
    private Collider playerCollider;
    private float transition;
    private bool initialized;

    private void Awake()
    {
        if (!BottomObject || !BottomPlayerObject || BottomObject == BottomPlayerObject)
        {
            enabled = false;
            return;
        }

        bottomScale = BottomObject.transform.localScale;
        bottomPlayerScale = BottomPlayerObject.transform.localScale;
        initialized = true;
    }

    private void OnEnable()
    {
        if (initialized)
            ShowTransition();
    }

    private void OnDisable()
    {
        playerCollider = null;
        transition = 0f;
        if (initialized && gameObject.activeInHierarchy)
            ShowTransition();
    }

    private void OnTriggerEnter(Collider other)
    {
        TrackPlayer(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TrackPlayer(other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other == playerCollider)
            playerCollider = null;
    }

    private void TrackPlayer(Collider other)
    {
        if (isActiveAndEnabled && other != playerCollider && !other.isTrigger && other.CompareTag("Player"))
            playerCollider = other;
    }

    private void Update()
    {
        if (playerCollider && (!playerCollider.enabled || !playerCollider.gameObject.activeInHierarchy))
            playerCollider = null;

        float target = playerCollider ? 1f : 0f;
        if (transition == target)
            return;

        transition = transitionDuration > 0f
            ? Mathf.MoveTowards(transition, target, Time.deltaTime / transitionDuration)
            : target;
        ShowTransition();
    }

    private void ShowTransition()
    {
        bool showPlayer = transition >= 0.5f;
        GameObject visible = showPlayer ? BottomPlayerObject : BottomObject;
        GameObject hidden = showPlayer ? BottomObject : BottomPlayerObject;
        Vector3 scale = showPlayer ? bottomPlayerScale : bottomScale;
        float width = showPlayer
            ? Mathf.SmoothStep(PlayerWidthAtSwap, 1f, (transition - 0.5f) * 2f)
            : Mathf.SmoothStep(1f, BottomWidthAtSwap, transition * 2f);

        scale.x *= width;
        scale.z *= width;
        visible.transform.localScale = scale;

        if (hidden.activeSelf)
            hidden.SetActive(false);
        if (!visible.activeSelf)
            visible.SetActive(true);
    }
}
