using System.Collections;
using UnityEngine;

public class EnergyDrinkItem :
    MonoBehaviour,
    IItem
{
    [SerializeField, Min(0.01f)] private float speedMultiplier = 3f;
    [SerializeField, Min(0.01f)] private float effectDuration = 10f;

    [Tooltip("使ってから元の場所に復活するまでの秒数（0以下なら復活しない）")]
    [SerializeField] private float respawnDelay = 10f;

    private Vector3 startPosition;
    private Quaternion startRotation;
    private bool startKinematic;
    private bool startGravity;
    private Rigidbody rb;

    private void Awake()
    {
        startPosition = transform.position;
        startRotation = transform.rotation;
        rb = GetComponent<Rigidbody>();

        if (rb != null)
        {
            startKinematic = rb.isKinematic;
            startGravity = rb.useGravity;
        }
    }

    public void PickUp(PlayerScript player)
    {
        Debug.Log("エナジードリンクを拾いました");
    }

    public void Use(
        PlayerScript player,
        bool isHeld)
    {
        if (!isHeld)
            return;

        Debug.Log("エナジードリンクを使用しました");

        player.EnergyDrink(speedMultiplier, effectDuration);

        DamageVignetteEffect.TryPlayBoostEffect(effectDuration);

        player.ClearHeldItem();

        if (respawnDelay <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        // 消して、しばらくしたら元の場所に戻す
        ResetToStartState();
        gameObject.SetActive(false);
        CoroutineRunner.Run(RespawnAfter(respawnDelay));
    }

    private IEnumerator RespawnAfter(float delay)
    {
        yield return new WaitForSeconds(delay);

        if (this != null)
            gameObject.SetActive(true);
    }

    /// <summary>持たれていた状態（Kinematic・コライダー無効）から、置いてあった状態に戻す</summary>
    private void ResetToStartState()
    {
        transform.SetPositionAndRotation(startPosition, startRotation);

        if (rb != null)
        {
            rb.isKinematic = startKinematic;
            rb.useGravity = startGravity;

            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        foreach (Collider c in GetComponentsInChildren<Collider>(true))
            c.enabled = true;
    }
}
