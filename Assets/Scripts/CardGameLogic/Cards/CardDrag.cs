using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class CardDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private RectTransform rectTransform;
    private Transform originalParent;
    private Image image;
    private Canvas canvas;
    private CardSlot sourceSlot;
    private bool wasDropped;
    private int originalSiblingIndex;
    private Vector2 originalAnchoredPosition;
    private Quaternion originalLocalRotation;
    private Vector3 originalLocalScale;
    private CardData card;
    private CardHover cardHover;
    private bool isDragging;
    private bool hasActiveDrag;

    private bool isReordering;
    private GameBoard reorderBoard;
    private int reorderRow;
    private int reorderCurrentColumn;

    public bool IsDragging => isDragging;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        image = GetComponent<Image>();
        card = GetComponent<CardData>();
        cardHover = GetComponent<CardHover>();
    }

    private void Start()
    {
        // Prefer nearest parent canvas, fallback to tagged canvas for older scene setups.
        canvas = GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            GameObject taggedCanvas = GameObject.FindGameObjectWithTag("Canvas");
            if (taggedCanvas != null)
            {
                canvas = taggedCanvas.GetComponent<Canvas>();
            }
        }

        if (canvas == null)
        {
            Debug.LogError("CardDrag: No Canvas found for drag calculations.");
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (GameManager.Instance.IsGameOver) return;

        originalParent = rectTransform.parent;
        sourceSlot = originalParent.GetComponent<CardSlot>();

        // Eine bereits platzierte (gesperrte) Karte darf nur vom Spieler und nur
        // innerhalb der eigenen Reihe waehrend seines Zuges umsortiert werden.
        isReordering = card.IsLocked;
        if (isReordering && (sourceSlot == null || !sourceSlot.IsPlayerSlot || !GameManager.Instance.IsPlayerTurn))
        {
            isReordering = false;
            return;
        }

        if (cardHover != null)
        {
            cardHover.PrepareForDrag();
        }

        originalSiblingIndex = rectTransform.GetSiblingIndex();
        originalAnchoredPosition = rectTransform.anchoredPosition;
        originalLocalRotation = rectTransform.localRotation;
        originalLocalScale = rectTransform.localScale;
        wasDropped = false;
        isDragging = true;
        hasActiveDrag = true;
        rectTransform.localRotation = Quaternion.identity;
        image.raycastTarget = false;

        if (isReordering)
        {
            reorderBoard = sourceSlot.Board;
            reorderRow = sourceSlot.Row;
            reorderCurrentColumn = sourceSlot.Column;
            reorderBoard.RemoveCard(reorderRow, reorderCurrentColumn);

            // Auf Canvas-Ebene ziehen, damit die Karte ueber den restlichen Reihen-Slots liegt.
            rectTransform.SetParent(canvas.transform, true);
            rectTransform.SetAsLastSibling();
        }
        else if (sourceSlot != null && card != null)
        {
            sourceSlot.RemoveCard(card);
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!hasActiveDrag || canvas == null) return;
        if (GameManager.Instance.IsGameOver) return;

        rectTransform.anchoredPosition += eventData.delta / canvas.scaleFactor;

        if (isReordering)
        {
            UpdateRowReorder(eventData);
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!hasActiveDrag) return;

        hasActiveDrag = false;
        isDragging = false;
        image.raycastTarget = true;

        if (GameManager.Instance.IsGameOver) return;

        if (isReordering)
        {
            FinishRowReorder();
            return;
        }

        if (!wasDropped)
        {
            rectTransform.SetParent(originalParent, false);
            rectTransform.SetSiblingIndex(originalSiblingIndex);
            rectTransform.anchoredPosition = originalAnchoredPosition;
            rectTransform.localRotation = originalLocalRotation;
            rectTransform.localScale = originalLocalScale;

            CardData cardData = GetComponent<CardData>();
            if (sourceSlot != null && cardData != null)
            {
                sourceSlot.RestoreCard(cardData);
            }
        }

    }

    public void MarkDropped()
    {
        wasDropped = true;
        isDragging = false;
        card.LockCard();
    }

    /// <summary>
    /// Ermittelt anhand der Zeiger-X-Position die naeheste Spalte innerhalb der aktuellen Reihe.
    /// Die Y-Position des Zeigers spielt bewusst keine Rolle, damit die Karte niemals die Reihe verlaesst.
    /// </summary>
    private int GetHoveredColumn(PointerEventData eventData)
    {
        int bestColumn = reorderCurrentColumn;
        float bestDistance = float.MaxValue;

        for (int c = 0; c < reorderBoard.Columns; c++)
        {
            CardSlot slot = reorderBoard.GetSlot(reorderRow, c);
            if (slot == null) continue;

            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(eventData.pressEventCamera, slot.transform.position);
            float distance = Mathf.Abs(screenPoint.x - eventData.position.x);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestColumn = c;
            }
        }

        return bestColumn;
    }

    /// <summary>
    /// Laesst den freien Slot (die Ausgangsposition der gezogenen Karte) der Hover-Spalte folgen.
    /// Jede Karte, die dabei "ueberholt" wird, rueckt einen Slot in Richtung der alten Luecke nach.
    /// </summary>
    private void UpdateRowReorder(PointerEventData eventData)
    {
        int hoveredColumn = GetHoveredColumn(eventData);
        if (hoveredColumn == reorderCurrentColumn) return;

        int step = hoveredColumn > reorderCurrentColumn ? 1 : -1;
        while (reorderCurrentColumn != hoveredColumn)
        {
            int fromColumn = reorderCurrentColumn + step;
            CardData shiftedCard = reorderBoard.GetCard(reorderRow, fromColumn);
            if (shiftedCard != null)
            {
                reorderBoard.MoveCardToSlot(reorderRow, reorderCurrentColumn, shiftedCard);
            }

            reorderBoard.RemoveCard(reorderRow, fromColumn);
            reorderCurrentColumn = fromColumn;
        }
    }

    private void FinishRowReorder()
    {
        isReordering = false;

        reorderBoard.MoveCardToSlot(reorderRow, reorderCurrentColumn, card);
        sourceSlot = reorderBoard.GetSlot(reorderRow, reorderCurrentColumn);

        EventManager.BoardChanged();
    }

    public void RestoreToOriginalPosition()
    {
        rectTransform.SetParent(originalParent, false);
        rectTransform.SetSiblingIndex(originalSiblingIndex);
        rectTransform.anchoredPosition = originalAnchoredPosition;
        rectTransform.localRotation = originalLocalRotation;
        rectTransform.localScale = originalLocalScale;
    }
}
