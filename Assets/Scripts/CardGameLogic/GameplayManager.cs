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

            // Logisch sofort aus dem Board entfernen, damit Scores, KI und Umsortieren
            // direkt mit dem korrekten Zustand arbeiten. Visuell bleibt die Karte bis zum
            // Ende der Aufloese-Animation sichtbar und wird erst danach geloescht und
            // in den Discard-Pile gelegt.
            opponentBoard.RemoveCard(row, column);

            // Waehrend der Animation darf die Karte nicht mehr gezogen/umsortiert werden.
            CardDrag cardDrag = targetCard.GetComponent<CardDrag>();
            if (cardDrag != null)
            {
                cardDrag.enabled = false;
            }

            StartCoroutine(StealCardRoutine(targetCard, playedByPlayer));
        }
    }

    /// <summary>
    /// Spielt den Dissolve-Effekt auf der (bereits logisch entfernten) gestohlenen Karte ab,
    /// legt sie danach in den Discard-Pile und zerstoert das GameObject.
    /// </summary>
    private IEnumerator StealCardRoutine(CardData targetCard, bool playedByPlayer)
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

        DeckManager.Instance.AddToDiscard(targetCard.Identity, playedByPlayer);

        if (targetCard != null)
        {
            Destroy(targetCard.gameObject);
        }

        // Erst jetzt ist die Karte im Discard-Pile -> Discard-Anzeige und Board-UI aktualisieren.
        EventManager.CardStolen();
        EventManager.BoardChanged();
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
