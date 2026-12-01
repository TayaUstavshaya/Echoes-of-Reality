using EchoesOfReality.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EchoesOfReality.UI
{
    /// <summary>
    /// Holographic arch display on WeaponArsenalStand showing current Energy Shards balance
    /// and a neon "В БОЙ / СЛЕДУЮЩАЯ ВОЛНА" button.
    /// </summary>
    public sealed class WeaponArsenalHUD : MonoBehaviour
    {
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private TMP_Text shardsBalanceText;
        [SerializeField] private Button nextWaveButton;
        [SerializeField] private TMP_Text nextWaveButtonLabel;

        private void OnEnable()
        {
            if (gameLoopController != null)
            {
                gameLoopController.OnShardsChanged += HandleShardsChanged;
                gameLoopController.OnStateChanged += HandleStateChanged;
                HandleShardsChanged(gameLoopController.EnergyShards);
                HandleStateChanged(gameLoopController.CurrentState);
            }

            if (nextWaveButton != null)
            {
                nextWaveButton.onClick.AddListener(OnNextWaveClicked);
            }
        }

        private void OnDisable()
        {
            if (gameLoopController != null)
            {
                gameLoopController.OnShardsChanged -= HandleShardsChanged;
                gameLoopController.OnStateChanged -= HandleStateChanged;
            }

            if (nextWaveButton != null)
            {
                nextWaveButton.onClick.RemoveListener(OnNextWaveClicked);
            }
        }

        private void HandleShardsChanged(int shards)
        {
            if (shardsBalanceText != null)
            {
                shardsBalanceText.SetText("SHARDS: {0}", shards);
            }
        }

        private void HandleStateChanged(GameState state)
        {
            if (nextWaveButtonLabel != null)
            {
                nextWaveButtonLabel.text = state == GameState.ShopPhase
                    ? "NEXT WAVE"
                    : "START BATTLE";
            }

            if (nextWaveButton != null)
            {
                nextWaveButton.interactable = state == GameState.ShopPhase || state == GameState.MainMenu;
            }
        }

        private void OnNextWaveClicked()
        {
            if (gameLoopController == null) return;

            if (gameLoopController.CurrentState == GameState.ShopPhase)
            {
                gameLoopController.NextWave();
            }
            else if (gameLoopController.CurrentState == GameState.MainMenu)
            {
                gameLoopController.StartRound();
            }
        }
    }
}
