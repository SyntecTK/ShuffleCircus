using System.Collections;
using UnityEngine;

public class GameplayManager : MonoBehaviour
{
    [SerializeField] private GameBoard _playerBoard;
    [SerializeField] private GameBoard _enemyBoard;

    [SerializeField] private TooltipManager tooltip;
    public TooltipManager Tooltip => tooltip;

    //-------------------------------- Unity Methods --------------------------------//
    private void Start()
    {
        GameManager.Instance.SetPlayerTurn(true);

        HandManager handManager = FindFirstObjectByType<HandManager>();
        if (handManager != null)
        {
            handManager.RefreshHandVisuals();
        }
    }

    private void OnEnable()
    {
        EventManager.OnCardDropped += HandleCardPlayed;
    }

    private void OnDisable()
    {
        EventManager.OnCardDropped -= HandleCardPlayed;
    }

    //------------------------------- Gameplay Logic -------------------------------//

    private void HandleCardPlayed(int row, int column, bool playedByPlayer)
    {
        GameBoard board = playedByPlayer ? _playerBoard : _enemyBoard;
        CardData card = board.GetCard(row, column);

        if (card == null)
        {
            Debug.LogWarning("GameplayManager: No card found in the specified slot.");
            return;
        }

        StealMatchingRankInRow(row, card.RankValue, playedByPlayer);
        if (board.IsFull())
        {
            GameManager.Instance.SetGameOver();
        }
        else
        {
            EventManager.BoardChanged();
        }
    }

    public void StealMatchingRankInRow(int row, int rank, bool playedByPlayer)
    {
        if (DeckManager.Instance == null)
        {
            Debug.LogWarning("GameplayManager: DeckManager instance not found.");
            return;
        }

        GameBoard opponentBoard = playedByPlayer ? _enemyBoard : _playerBoard;
        if (opponentBoard == null)
        {
            Debug.LogWarning("GameplayManager: Opponent board reference is missing.");
            return;
        }

        int columnCount = opponentBoard.grid.GetLength(1);
        for (int column = 0; column < columnCount; column++)
        {
            CardData targetCard = opponentBoard.GetCard(row, column);
            if (targetCard == null || targetCard.RankValue != rank)
            {
                continue;
            }

            if (ArtifactManager.Instance != null &&
                !ArtifactManager.Instance.CanCardBeStolen(targetCard, rank, opponentBoard))
            {
                continue;
            }

            // Karte bleibt bis zum Ende der Aufloese-Animation im Board sichtbar
            // und wird erst danach tatsaechlich entfernt, geloescht und in den Discard-Pile gelegt.
            StartCoroutine(StealCardRoutine(opponentBoard, row, column, targetCard, playedByPlayer));
        }
        EventManager.CardStolen();
    }

    /// <summary>
    /// Spielt den Dissolve-Effekt auf der gestohlenen Karte ab und entfernt sie erst danach
    /// aus dem Board, legt sie in den Discard-Pile und zerstoert das GameObject.
    /// </summary>
    private IEnumerator StealCardRoutine(GameBoard opponentBoard, int row, int column, CardData targetCard, bool playedByPlayer)
    {
        CardDissolveEffect dissolveEffect = targetCard.GetComponent<CardDissolveEffect>();
        if (dissolveEffect == null)
        {
            dissolveEffect = targetCard.gameObject.AddComponent<CardDissolveEffect>();
        }
        AudioSource audioSource = targetCard.GetComponent<AudioSource>();
        if (audioSource != null)
        {
            audioSource.Play();
        }
        bool dissolveFinished = false;
        dissolveEffect.Dissolve(onComplete: () => dissolveFinished = true);
        yield return new WaitUntil(() => dissolveFinished);

        if (opponentBoard.GetCard(row, column) == targetCard)
        {
            opponentBoard.RemoveCard(row, column);
        }

        DeckManager.Instance.AddToDiscard(targetCard.Identity, playedByPlayer);

        if (targetCard != null)
        {
            Destroy(targetCard.gameObject);
        }
    }

    //------------------------------- Getters -------------------------------//

    public GameBoard GetPlayerBoard()
    {
        return _playerBoard;
    }

    public GameBoard GetEnemyBoard()
    {
        return _enemyBoard;
    }
}
