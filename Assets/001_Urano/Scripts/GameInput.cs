using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// ゲーム中の入力を Input System でまとめて扱う。キーボード/マウスとゲームパッドの両方に対応。
/// どのスクリプトからも GameInput.MoveValue のように読むだけでよい（準備は自動）。
///
///   操作          キーボード/マウス   ゲームパッド（Xbox / PlayStation）
///   移動          WASD                左スティック
///   視点          マウス              右スティック
///   ジャンプ      Space               A / ×
///   しゃがむ      左Ctrl              B / ○
///   調べる・使う  E                   X / □
///   拾う・置く    F                   Y / △
///   ポーズ        Esc                 Start / Options
///   ノベル送り    左クリック          A / ×
/// </summary>
public static class GameInput
{
    private static InputActionMap map;

    private static InputAction move;
    private static InputAction lookMouse;
    private static InputAction lookStick;
    private static InputAction jump;
    private static InputAction crouch;
    private static InputAction interact;
    private static InputAction pickUp;
    private static InputAction pause;
    private static InputAction advance;

    /// <summary>移動入力（-1〜1、スティックはアナログ値）</summary>
    public static Vector2 MoveValue => Get(ref move).ReadValue<Vector2>();

    /// <summary>このフレームのマウス移動量（ピクセル）</summary>
    public static Vector2 LookMouseDelta => Get(ref lookMouse).ReadValue<Vector2>();

    /// <summary>右スティックの傾き（-1〜1）</summary>
    public static Vector2 LookStickValue => Get(ref lookStick).ReadValue<Vector2>();

    public static bool JumpPressed => Get(ref jump).WasPressedThisFrame();
    public static bool JumpHeld => Get(ref jump).IsPressed();
    public static bool CrouchHeld => Get(ref crouch).IsPressed();
    public static bool InteractPressed => Get(ref interact).WasPressedThisFrame();
    public static bool PickUpPressed => Get(ref pickUp).WasPressedThisFrame();
    public static bool PausePressed => Get(ref pause).WasPressedThisFrame();
    public static bool AdvancePressed => Get(ref advance).WasPressedThisFrame();

    /// <summary>最後に触ったのがゲームパッドか（UI の選択表示などに使う）</summary>
    public static bool UsingGamepad
    {
        get
        {
            Gamepad pad = Gamepad.current;
            Mouse mouse = Mouse.current;
            if (pad == null) return false;
            if (mouse == null) return true;
            return pad.lastUpdateTime >= mouse.lastUpdateTime;
        }
    }

    // ドメインリロードを切っている設定でも、再生のたびに作り直す
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        map?.Disable();
        map?.Dispose();
        map = null;
    }

    private static InputAction Get(ref InputAction action)
    {
        if (map == null)
            Create();

        return action;
    }

    private static void Create()
    {
        map = new InputActionMap("Game");

        move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");
        move.AddBinding("<Gamepad>/leftStick");

        lookMouse = map.AddAction("LookMouse", InputActionType.Value, "<Mouse>/delta", expectedControlLayout: "Vector2");
        lookStick = map.AddAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick", expectedControlLayout: "Vector2");

        jump = Button("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
        crouch = Button("Crouch", "<Keyboard>/leftCtrl", "<Gamepad>/buttonEast");
        interact = Button("Interact", "<Keyboard>/e", "<Gamepad>/buttonWest");
        pickUp = Button("PickUp", "<Keyboard>/f", "<Gamepad>/buttonNorth");
        pause = Button("Pause", "<Keyboard>/escape", "<Gamepad>/start");
        advance = Button("Advance", "<Mouse>/leftButton", "<Gamepad>/buttonSouth");

        map.Enable();
    }

    private static InputAction Button(string name, params string[] bindings)
    {
        InputAction action = map.AddAction(name, InputActionType.Button);
        foreach (string b in bindings)
            action.AddBinding(b);
        return action;
    }
}
