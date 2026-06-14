using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class DraggablePiece : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public const float PreviewCellSize = 54f;

    public Vector2Int[] Shape { get; private set; }
    public bool IsPlaced { get; private set; }
    public Color BlockColor { get; private set; }

    private BlockBlastGame game;
    private RectTransform rect;
    private CanvasGroup canvasGroup;
    private Transform originalParent;
    private Vector2 originalPosition;
    private Vector2 dragPosition;

    public void Initialize(BlockBlastGame owner, Vector2Int[] shape, Color color)
    {
        game = owner;
        Shape = shape;
        BlockColor = color;
        rect = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();
        GetComponent<Image>().raycastTarget = true;

        int maxX = 0;
        int maxY = 0;
        foreach (Vector2Int point in shape)
        {
            maxX = Mathf.Max(maxX, point.x);
            maxY = Mathf.Max(maxY, point.y);
        }

        foreach (Vector2Int point in shape)
        {
            GameObject block = new GameObject("Block", typeof(RectTransform), typeof(Image));
            block.transform.SetParent(transform, false);
            RectTransform blockRect = block.GetComponent<RectTransform>();
            blockRect.anchorMin = blockRect.anchorMax = new Vector2(0.5f, 0.5f);
            blockRect.sizeDelta = new Vector2(PreviewCellSize - 5f, PreviewCellSize - 5f);
            blockRect.anchoredPosition = new Vector2(
                (point.x - maxX * 0.5f) * PreviewCellSize,
                (point.y - maxY * 0.5f) * PreviewCellSize);
            Image blockImage = block.GetComponent<Image>();
            blockImage.color = color;
            blockImage.raycastTarget = false;
            Outline outline = block.AddComponent<Outline>();
            outline.effectColor = BlockBlastGame.Shade(color, 0.55f);
            outline.effectDistance = new Vector2(3f, -3f);

            Image highlight = NewLayer("TopHighlight", block.transform, true);
            highlight.color = BlockBlastGame.Tint(color, 0.4f);
            Image shadow = NewLayer("BottomShadow", block.transform, false);
            shadow.color = BlockBlastGame.Shade(color, 0.42f);
        }
    }

    private static Image NewLayer(string name, Transform parent, bool top)
    {
        GameObject layer = new GameObject(name, typeof(RectTransform), typeof(Image));
        layer.transform.SetParent(parent, false);
        RectTransform layerRect = layer.GetComponent<RectTransform>();
        layerRect.anchorMin = new Vector2(0.08f, top ? 0.72f : 0.06f);
        layerRect.anchorMax = new Vector2(0.92f, top ? 0.93f : 0.27f);
        layerRect.offsetMin = Vector2.zero;
        layerRect.offsetMax = Vector2.zero;
        Image image = layer.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (IsPlaced) return;
        originalParent = transform.parent;
        originalPosition = rect.anchoredPosition;
        transform.SetParent(game.DragLayer, true);
        transform.SetAsLastSibling();
        rect.localScale = Vector3.one * game.DragPieceScale;
        canvasGroup.blocksRaycasts = false;
        UpdateDrag(eventData.position);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (IsPlaced) return;
        UpdateDrag(eventData.position);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (IsPlaced) return;
        canvasGroup.blocksRaycasts = true;
        if (!game.TryPlace(this, dragPosition))
        {
            game.PlayDenySound();
            transform.SetParent(originalParent, false);
            rect.anchoredPosition = originalPosition;
            rect.localScale = Vector3.one;
        }
    }

    private void UpdateDrag(Vector2 pointerPosition)
    {
        dragPosition = pointerPosition + Vector2.up * 260f;
        rect.position = dragPosition;
        game.ShowPlacementPreview(Shape, dragPosition);
    }

    public void MarkPlaced()
    {
        IsPlaced = true;
        Destroy(gameObject);
    }
}
