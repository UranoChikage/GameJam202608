using UnityEngine;

public class Cannonball : MonoBehaviour,IItem,ICannonball
{
    [Tooltip("外れたとき、何秒後に消して元の位置へ戻すか")]
    [SerializeField, Min(0.1f)] private float missReturnTime = 3f;

    // Rigidbodyコンポーネントを保持するプロパティ
    public Rigidbody rb { get; set; }

    private bool fired;          // 大砲で撃たれて飛んでいる最中
    private float missTimer;
    private float hideAt = -1f;  // 的・壁に当たったあと消す時刻

    // Rigidbodyコンポーネントを取得するためのStartメソッド
    private void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    private void Update()
    {
        if (!fired)
            return;

        // 的・壁に当たった：相手側の当たり処理が済んでから消す
        if (hideAt >= 0f && Time.time >= hideAt)
        {
            fired = false;
            hideAt = -1f;
            gameObject.SetActive(false);
            return;
        }

        // 外れた：しばらくしたら消して元の位置へ戻す（取り直せるように）
        missTimer -= Time.deltaTime;
        if (missTimer <= 0f)
            ReturnToStart();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!fired || hideAt >= 0f)
            return;

        bool hitTarget =
            collision.gameObject.GetComponentInParent<BreakableWall>() != null ||
            collision.gameObject.GetComponentInParent<Target>() != null;

        if (hitTarget)
            hideAt = Time.time + 0.05f;
    }

    private void ReturnToStart()
    {
        fired = false;

        if (TryGetComponent(out ItemRespawnPoint respawn))
            respawn.ResetToStart();
        else
            gameObject.SetActive(false);
    }

    // IItemインターフェースのUseメソッドの実装
    public void Use(PlayerScript player, bool interactFailed)
    {
        if (player)
        {
            player.DropOrPickUp();
            rb.AddForce(player.Forward * 5, ForceMode.Impulse);
            Debug.Log("使った");
        }
    }

    // 大砲の玉を拾うメソッド
    public void PickUp(PlayerScript player)
    {
        fired = false;
        hideAt = -1f;
        Debug.Log("大砲の玉を拾った");
    }

    // 大砲の玉を発射するメソッド
    public void Fire(float power, Vector3 direction)
    {
        if (rb != null)
        {
            rb.AddForce(direction * power, ForceMode.Impulse);
            fired = true;
            hideAt = -1f;
            missTimer = missReturnTime;
        }
        else
        {
            Debug.LogWarning("Rigidbody is not assigned for the cannonball.");
        }
    }
    // 大砲の玉の位置を設定するメソッド
    public void SetPos(Vector3 pos,PlayerScript p)
    {
        p.DropOrPickUp();
        rb.position = pos;
    }
}
