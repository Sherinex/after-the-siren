using UnityEngine;

[RequireComponent(typeof(Camera))]
public class ShopCameraFraming : MonoBehaviour
{
    [SerializeField] private RectTransform shopPanel;

    // World-space limits of the expanded board.
    private const float BoardHeight = 17f;
    private const float BoardWidth = 36f;
    private const float HudHeight = 120f;

    private Camera boardCamera;
    private RectTransform canvasRect;

    private void Awake()
    {
        boardCamera = GetComponent<Camera>();
        canvasRect = (RectTransform)shopPanel.GetComponentInParent<Canvas>().rootCanvas.transform;
    }

    private void LateUpdate()
    {
        float height = canvasRect.rect.height;
        float bottomMargin = shopPanel.rect.height;
        float availableHeight = height - HudHeight - bottomMargin;
        if (availableHeight <= 0f || boardCamera.pixelHeight == 0) return;

        float boardFraction = availableHeight / height;
        float halfHeight = Mathf.Max(BoardHeight / boardFraction, BoardWidth / boardCamera.aspect) * 0.5f;
        float centerY = halfHeight * (HudHeight - bottomMargin) / height;
        boardCamera.orthographicSize = halfHeight;
        Vector3 position = transform.position;
        position.x = 0f;
        position.y = centerY;
        transform.position = position;
    }
}
