using UnityEngine;
using UnityEngine.InputSystem;

namespace CustomTower
{
    /// <summary>3D 쿼터뷰 카메라. WASD/방향키 또는 화면 가장자리로 이동, 마우스 휠로 확대/축소,
    /// 마우스 오른쪽 버튼을 누른 채 좌우로 끌어 Y축 회전, 위아래로 끌어 X축 회전(처음 각도 ±15°).</summary>
    public class CameraController : MonoBehaviour
    {
        public Vector3 focus = Vector3.zero;
        public float distance = 17f;
        public float minDistance = 7f;
        public float maxDistance = 28f;
        public float pitch = 50f;
        public float yaw = 45f;
        public float panSpeed = 9f;
        [Tooltip("우클릭 드래그로 돌릴 때 마우스 1픽셀당 회전 각도 (좌우·위아래 공통)")]
        public float rotateSensitivity = 0.3f;
        [Tooltip("우클릭 위아래 드래그로 기울일 수 있는 각도. 처음 Pitch 기준으로 위아래 각각")]
        public float pitchLimit = 15f;
        [Tooltip("우클릭 후 이만큼(픽셀) 넘게 끌면 회전으로 본다. 그보다 적게 움직이고 떼면 일반 우클릭(건설 취소 등)")]
        public float dragThreshold = 6f;
        public float edgeSize = 6f;
        [Tooltip("화면 가장자리로 카메라 이동. 에디터에서는 Game 뷰 밖으로 마우스가 나갈 때 오작동해 기본으로 끔")]
        public bool edgePanInEditor = false;

        Vector2 bounds = new Vector2(10f, 7f);
        float dragAmount;
        float basePitch;

        void Awake() => basePitch = pitch; // 처음 시점 기준으로 위아래 pitchLimit만큼만 기울일 수 있다
        bool dragging;

        public void SetBounds(Vector2 halfExtents) => bounds = halfExtents;

        /// <summary>
        /// 이번 프레임에 회전 없이 우클릭을 뗐다 (= 일반 우클릭). 드래그로 카메라를 돌렸으면 false.
        /// 회전하다 손을 뗄 때 건설이 취소되지 않도록 우클릭 동작은 이것으로 판단한다.
        /// </summary>
        public bool RightClicked
        {
            get
            {
                var mouse = Mouse.current;
                return mouse != null && mouse.rightButton.wasReleasedThisFrame && !dragging;
            }
        }

        void Update()
        {
            // 드래그 판정은 Update에서 해 두어, 같은 프레임의 GameManager가 RightClicked를 정확히 읽게 한다
            var mouse = Mouse.current;
            if (mouse == null) return;
            if (mouse.rightButton.wasPressedThisFrame)
            {
                dragAmount = 0f;
                dragging = false;
            }
            if (mouse.rightButton.isPressed && !mouse.rightButton.wasPressedThisFrame)
            {
                Vector2 d = mouse.delta.ReadValue();
                dragAmount += d.magnitude;
                if (dragAmount > dragThreshold) dragging = true;
                if (dragging)
                {
                    // 좌우: Y축 회전 / 위아래: X축 회전 (위로 끌면 고개를 들고, 아래로 끌면 내려다본다)
                    yaw = Mathf.Repeat(yaw + d.x * rotateSensitivity, 360f);
                    pitch = Mathf.Clamp(pitch - d.y * rotateSensitivity, basePitch - pitchLimit, basePitch + pitchLimit);
                }
            }
        }

        void LateUpdate()
        {
            Vector2 input = Vector2.zero;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1;
            }

            if (mouse != null)
            {
                Vector2 mp = mouse.position.ReadValue();
                bool insideScreen = mp.x >= 0f && mp.y >= 0f && mp.x <= Screen.width && mp.y <= Screen.height;
                bool edgePan = !Application.isEditor || edgePanInEditor;
                if (edgePan && Application.isFocused && insideScreen && !mouse.rightButton.isPressed)
                {
                    if (mp.x <= edgeSize) input.x -= 1;
                    else if (mp.x >= Screen.width - edgeSize) input.x += 1;
                    if (mp.y <= edgeSize) input.y -= 1;
                    else if (mp.y >= Screen.height - edgeSize) input.y += 1;
                }

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * 1.5f, minDistance, maxDistance);
            }

            Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 move = yawRot * new Vector3(input.x, 0f, input.y);
            focus += move * panSpeed * (distance / 17f) * Time.unscaledDeltaTime;
            focus.x = Mathf.Clamp(focus.x, -bounds.x, bounds.x);
            focus.z = Mathf.Clamp(focus.z, -bounds.y, bounds.y);

            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            transform.position = focus - transform.forward * distance;
        }
    }
}
