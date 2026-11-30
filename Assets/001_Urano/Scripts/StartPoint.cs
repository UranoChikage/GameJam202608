using UnityEngine;

public class StartPoint : MonoBehaviour
{
    [SerializeField] private string playerTag = "Player";

    private void Start()
    {
        // Editor の「ここからプレイ」で開始位置が指定されていれば、スタート地点ごとそこへ移す
        // （死んだときのリスポーンもテスト地点からになる）
        if (PlayFromHereOverride.TryGet(gameObject.scene.path, out Vector3 position, out float yaw))
        {
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        }

        PlacePlayerHere();
    }

    /// <summary>外部（ダメージ処理や落下判定など）から呼び出してプレイヤーをこの地点に戻す</summary>
    public void Respawn()
    {
        PlacePlayerHere();
    }

    private void PlacePlayerHere()
    {
        GameObject player = GameObject.FindGameObjectWithTag(playerTag);
        if (player == null) return;

        if (player.TryGetComponent<Rigidbody>(out var rb))
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = transform.position;
            rb.rotation = transform.rotation;
        }
        else
        {
            player.transform.SetPositionAndRotation(transform.position, transform.rotation);
        }

        // FPSCameraControllerが毎FixedUpdateでDirControllerのYawに合わせて回転させ直すため、
        // ここでリセットしないと次のFixedUpdateで向きが元に戻ってしまう
        if (DirController.Instance != null)
        {
            DirController.Instance.SetDirection(transform.eulerAngles.y, 0f);
        }
    }
}
