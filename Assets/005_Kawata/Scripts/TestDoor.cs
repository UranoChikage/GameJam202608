using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public class TestDoor : MonoBehaviour, IInteractable
{
    [SerializeField]
    private int doorKeyID;

    [Tooltip("鍵で開いた瞬間に呼ばれる（例：EnemyAlarm.Trigger で敵を一斉に向かわせる）")]
    [SerializeField]
    private UnityEvent onOpened;

    public void Interact(PlayerScript player)
    {
        if (player.HeldItem is IKey key)
        {
            if (key.KeyID == doorKeyID)
            {

                OpenDoor();
                player.ConsumeHeldItem();
            }
            else
            {
                Debug.Log("鍵が違います");
            }
        }
    }
    private void OpenDoor()
    {
        Debug.Log("ドアが開いた！");
        // 先に扉を消してからイベントを呼ぶ（NavMesh の焼き直しが「扉なし」の形で作られるように）
        gameObject.SetActive(false);
        onOpened?.Invoke();
    }
}
