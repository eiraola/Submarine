using System;
using System.Collections.Generic;
using Submarine.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Submarine.UI
{
    /// <summary>
    /// Lo común a las pantallas que se abren en la sala o a bordo: abrir y cerrar, foco, una petición a la vez y el mensaje del pie.
    /// Sin reglas propias. Mostrar la pantalla es cosa de <see cref="MainMenuScreen"/>.
    /// </summary>
    public abstract class StationPanel : MonoBehaviour
    {
        const string HiddenClass = "hidden";
        const long MessageMs = 3000;

        [SerializeField] UIDocument document;
        [SerializeField] NetworkManager networkManager;
        [SerializeField] ExpeditionHud expedition;

        // De arriba abajo, sin el de cerrar.
        readonly List<Button> buttons = new List<Button>();
        readonly List<StationLine> lines = new List<StationLine>();
        readonly List<Upgrade> upgrades = new List<Upgrade>();

        Label message;
        Button closeButton;
        IVisualElementScheduledItem messageHide;

        NetworkObject player;
        bool wasOpen, isAwaitingAnswer;

        /// <summary>Se ha abierto (cierto) o cerrado, por el motivo que sea.</summary>
        public event Action<bool> Toggled;

        /// <summary>El primero que se puede pulsar.</summary>
        public Button FirstButton
        {
            get
            {
                foreach (var button in buttons)
                {
                    if (CanPress(button))
                    {
                        return button;
                    }
                }

                return closeButton;
            }
        }

        protected abstract OpenPanel Panel { get; }

        /// <summary>Lo que se lee si el anfitrión responde que está cerrada.</summary>
        protected virtual string ClosedText => string.Empty;

        // Null sin jugador en la partida.
        protected PlayerAvatar Avatar { get; private set; }
        protected PlayerInteraction Interaction { get; private set; }
        protected Crew Crew => Avatar.Crew;
        protected Store Store { get; private set; }

        /// <summary>Busca los elementos y añade los botones con <see cref="AddButton"/> y <see cref="AddLine"/>, de arriba abajo.</summary>
        protected abstract void FindElements(VisualElement root);

        /// <summary>Cada fotograma con la pantalla abierta: solo escribe si algo ha cambiado.</summary>
        protected abstract void Refresh();

        /// <summary>Lo escrito ya no vale.</summary>
        protected abstract void Forget();

        void OnEnable()
        {
            var root = document.rootVisualElement;
            buttons.Clear();
            lines.Clear();
            upgrades.Clear();
            FindElements(root);
            messageHide = message.schedule.Execute(() => SetVisible(message, false));
        }

        void OnDisable()
        {
            messageHide.Pause();
            SetPlayer(null);
        }

        protected void SetFooter(Label messageLabel, Button close)
        {
            message = messageLabel;
            closeButton = close;
            close.clicked += Close;
        }

        protected void AddButton(Button button, Action onPressed)
        {
            button.clicked += onPressed;
            buttons.Add(button);
        }

        protected void AddLine(VisualElement row, Upgrade upgrade)
        {
            var line = new StationLine(row);
            AddButton(line.Button, () => Buy(upgrade));
            lines.Add(line);
            upgrades.Add(upgrade);
        }

        // Cada fotograma: la E se pierde si no se lee en el suyo, y los datos cambian al momento.
        // Con la pantalla cerrada solo mira si se ha abierto.
        void Update()
        {
            var current = networkManager.IsConnectedClient ? networkManager.LocalClient.PlayerObject : null;
            if (current != player)
            {
                SetPlayer(current);
            }

            // Un avatar destruido cuenta como ninguno.
            var isOpen = player != null && Interaction.Panel == Panel;
            if (isOpen != wasOpen)
            {
                wasOpen = isOpen;
                if (isOpen)
                {
                    isAwaitingAnswer = false;
                    SetVisible(message, false);
                    Forget();
                    Refresh();
                }

                // Sin mirar la E en este fotograma: puede ser la misma que la ha abierto.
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
            if (Interaction != null)
            {
                Interaction.ClosePanel();
            }
        }

        void SetPlayer(NetworkObject newPlayer)
        {
            // Aunque la tienda ya se haya destruido, la suscripción se quita igual.
            if (Store is not null)
            {
                Store.Answered -= OnAnswered;
            }

            if (Avatar is not null)
            {
                OnAvatarLost();
            }

            player = newPlayer;
            Avatar = null;
            Interaction = null;
            Store = null;
            if (player != null)
            {
                Avatar = player.GetComponent<PlayerAvatar>();
                Interaction = player.GetComponent<PlayerInteraction>();
                Store = Crew.Store;
                Store.Answered += OnAnswered;
                OnAvatarFound();
            }
        }

        /// <summary>Hay un <see cref="Avatar"/> nuevo, también con la pantalla cerrada.</summary>
        protected virtual void OnAvatarFound()
        {
        }

        /// <summary><see cref="Avatar"/> puede estar ya destruido.</summary>
        protected virtual void OnAvatarLost()
        {
        }

        /// <summary>Escribe todas las filas.</summary>
        /// <param name="write">El nombre, el efecto y lo que se lee al no quedar más, según el nivel actual.</param>
        protected void ShowLines(Func<Upgrade, int, (string name, string value, string done)> write)
        {
            for (var i = 0; i < lines.Count; i++)
            {
                var level = Store.LevelOf(upgrades[i], Avatar);
                var (title, value, done) = write(upgrades[i], level);
                lines[i].Show(title, value, Store.PriceOf(upgrades[i], level + 1), done, Store.Money);
            }
        }

        // Si el botón con foco se deshabilita u oculta, el teclado se quedaría sin nada que pulsar.
        void KeepFocus()
        {
            var focused = closeButton.focusController?.focusedElement;
            if (focused == null || (focused is Button button && !CanPress(button)))
            {
                FirstButton.Focus();
            }
        }

        // Peticiones

        /// <summary>Con otra sin responder no hace nada.</summary>
        protected void Ask(Action request)
        {
            if (!isAwaitingAnswer)
            {
                isAwaitingAnswer = true;
                request();
            }
        }

        void Buy(Upgrade upgrade) => Ask(() => Store.BuyRpc(upgrade, Store.LevelOf(upgrade, Avatar) + 1));

        void OnAnswered(StoreAnswer answer)
        {
            // La respuesta llega a todas las pantallas: solo la enseña la que preguntó.
            if (!isAwaitingAnswer)
            {
                return;
            }

            isAwaitingAnswer = false;
            if (answer == StoreAnswer.Done)
            {
                return;
            }

            // «Cerrada» no cabe en el panel: la inmersión que lo provoca también lo cierra.
            var text = answer == StoreAnswer.Closed ? ClosedText : StoreText.Refusal(answer);
            if (Interaction.Panel != Panel || answer == StoreAnswer.Closed)
            {
                expedition.ShowActionNotice(text);
                return;
            }

            ShowMessage(text);
        }

        /// <summary>Al pie, un momento.</summary>
        protected void ShowMessage(string text)
        {
            message.text = text;
            SetVisible(message, true);
            messageHide.ExecuteLater(MessageMs);
        }

        static bool CanPress(Button button) => button.enabledSelf && !button.ClassListContains(HiddenClass);

        protected static void SetVisible(VisualElement element, bool isVisible)
        {
            element.EnableInClassList(HiddenClass, !isVisible);
        }
    }
}
