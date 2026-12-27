using System;
using Submarine.Loot;
using Submarine.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Submarine.UI
{
    /// <summary>
    /// Rellena storeScreen y pide las ventas y compras de este jugador. Sin reglas propias: decide <see cref="Store"/>.
    /// Mostrar la pantalla es cosa de <see cref="MainMenuScreen"/>.
    /// </summary>
    public sealed class StorePanel : MonoBehaviour
    {
        const string HiddenClass = "hidden";
        const long MessageMs = 3000;

        [SerializeField] UIDocument document;
        [SerializeField] NetworkManager networkManager;
        [SerializeField] ExpeditionHud expedition;

        Label storeMoney, storeCargo, storeCarried, storeUpgrade, storeMissing, storeMessage;
        Button sellButton, buyButton, storeCloseButton;
        IVisualElementScheduledItem messageHide;

        NetworkObject player;
        PlayerAvatar avatar;
        PlayerInteraction interaction;
        Crew crew;
        Store store;

        bool wasOpen, isAwaitingAnswer;

        // Lo que hay escrito, para no crear otro texto si no cambia. Null: nada todavía.
        (int money, int cogs, int carried, int speedLevel)? shown;

        /// <summary>La tienda se ha abierto (cierto) o cerrado, por el motivo que sea.</summary>
        public event Action<bool> Toggled;

        /// <summary>El primero que se puede pulsar.</summary>
        public Button FirstButton => CanPress(sellButton) ? sellButton : CanPress(buyButton) ? buyButton : storeCloseButton;

        void OnEnable()
        {
            var root = document.rootVisualElement;
            storeMoney = root.Q<Label>("storeMoney");
            storeCargo = root.Q<Label>("storeCargo");
            storeCarried = root.Q<Label>("storeCarried");
            storeUpgrade = root.Q<Label>("storeUpgrade");
            storeMissing = root.Q<Label>("storeMissing");
            storeMessage = root.Q<Label>("storeMessage");
            sellButton = root.Q<Button>("sellButton");
            buyButton = root.Q<Button>("buyButton");
            storeCloseButton = root.Q<Button>("storeCloseButton");

            sellButton.clicked += Sell;
            buyButton.clicked += Buy;
            storeCloseButton.clicked += Close;
            messageHide = storeMessage.schedule.Execute(() => SetVisible(storeMessage, false));
            shown = null;
        }

        void OnDisable()
        {
            sellButton.clicked -= Sell;
            buyButton.clicked -= Buy;
            storeCloseButton.clicked -= Close;
            messageHide.Pause();
            SetPlayer(null);
        }

        // Cada fotograma: la E se pierde si no se lee en el suyo, y los datos cambian al momento.
        // Con la tienda cerrada solo mira si se ha abierto.
        void Update()
        {
            var current = networkManager.IsConnectedClient ? networkManager.LocalClient.PlayerObject : null;
            if (current != player)
            {
                SetPlayer(current);
            }

            // Un avatar destruido cuenta como ninguno.
            var isOpen = player != null && interaction.IsStoreOpen;
            if (isOpen != wasOpen)
            {
                wasOpen = isOpen;
                if (isOpen)
                {
                    Prepare();
                }

                // Sin mirar la E en este fotograma: puede ser la misma que ha abierto la tienda.
                Toggled?.Invoke(isOpen);
                return;
            }

            if (!isOpen)
            {
                return;
            }

            Refresh();
            KeepFocus();
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                Close();
            }
        }

        /// <summary><see cref="Toggled"/> llega en el fotograma siguiente.</summary>
        public void Close()
        {
            if (interaction != null)
            {
                interaction.CloseStore();
            }
        }

        void SetPlayer(NetworkObject newPlayer)
        {
            // Aunque la tienda ya se haya destruido, la suscripción se quita igual.
            if (store is not null)
            {
                store.Answered -= OnAnswered;
            }

            player = newPlayer;
            avatar = null;
            interaction = null;
            crew = null;
            store = null;
            if (player != null)
            {
                avatar = player.GetComponent<PlayerAvatar>();
                interaction = player.GetComponent<PlayerInteraction>();
                crew = avatar.Crew;
                store = crew.Store;
                store.Answered += OnAnswered;
            }
        }

        void Prepare()
        {
            isAwaitingAnswer = false;
            SetVisible(storeMessage, false);
            Refresh();
        }

        void Refresh()
        {
            var money = store.Money;
            var cogs = crew.Trunk.Cogs;
            var carried = avatar.Inventory.Items.CountCogs(avatar.Inventory.Settings);
            var speedLevel = crew.Vessel.SpeedLevel;
            var data = (money, cogs, carried, speedLevel);
            if (shown == data)
            {
                return;
            }

            shown = data;
            storeMoney.text = StoreText.Money(money);
            storeCargo.text = StoreText.Cargo(cogs, cogs * avatar.Inventory.Settings.Items[LootSettings.Cog].Value);
            storeCarried.text = StoreText.Carried(carried);
            SetVisible(storeCarried, carried > 0);
            sellButton.SetEnabled(cogs > 0);
            ShowUpgrade(money, speedLevel);
        }

        void ShowUpgrade(int money, int speedLevel)
        {
            // El nivel 1 es la posición 0: la del nivel siguiente coincide con el número del actual.
            var levels = crew.Vessel.Settings.SpeedLevels;
            var currentKmh = levels[speedLevel - 1].MaxSpeedKmh;
            var hasNext = speedLevel < levels.Count;
            SetVisible(buyButton, hasNext);
            if (!hasNext)
            {
                storeUpgrade.text = StoreText.MaxUpgrade(speedLevel, currentKmh);
                SetVisible(storeMissing, false);
                return;
            }

            var next = levels[speedLevel];
            var missing = next.Price - money;
            storeUpgrade.text = StoreText.Upgrade(speedLevel + 1, currentKmh, next.MaxSpeedKmh, next.Price);
            storeMissing.text = StoreText.Missing(missing);
            SetVisible(storeMissing, missing > 0);
            buyButton.SetEnabled(missing <= 0);
        }

        // Si el botón con foco se deshabilita u oculta, el teclado se quedaría sin nada que pulsar.
        void KeepFocus()
        {
            var focused = storeCloseButton.focusController?.focusedElement;
            if (focused == null || (focused is Button button && !CanPress(button)))
            {
                FirstButton.Focus();
            }
        }

        void Sell()
        {
            if (!isAwaitingAnswer)
            {
                isAwaitingAnswer = true;
                store.SellRpc();
            }
        }

        void Buy()
        {
            if (!isAwaitingAnswer)
            {
                isAwaitingAnswer = true;
                store.BuySpeedRpc(crew.Vessel.SpeedLevel + 1);
            }
        }

        void OnAnswered(StoreAnswer answer)
        {
            isAwaitingAnswer = false;
            if (answer == StoreAnswer.Done)
            {
                return;
            }

            // «La tienda está cerrada» no cabe en el panel: la inmersión que lo provoca también lo cierra.
            var text = StoreText.Refusal(answer);
            if (!interaction.IsStoreOpen || answer == StoreAnswer.Closed)
            {
                expedition.ShowActionNotice(text);
                return;
            }

            storeMessage.text = text;
            SetVisible(storeMessage, true);
            messageHide.ExecuteLater(MessageMs);
        }

        static bool CanPress(Button button) => button.enabledSelf && !button.ClassListContains(HiddenClass);

        static void SetVisible(VisualElement element, bool isVisible)
        {
            element.EnableInClassList(HiddenClass, !isVisible);
        }
    }
}
