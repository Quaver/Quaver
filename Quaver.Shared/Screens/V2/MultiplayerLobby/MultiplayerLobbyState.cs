using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Quaver.API.Enums;
using Quaver.Server.Client;
using Quaver.Server.Client.Enums;
using Quaver.Server.Client.Handlers;
using Quaver.Server.Client.Objects.Multiplayer;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Helpers;
using Quaver.Shared.Online;
using Quaver.Shared.Screens.MultiplayerLobby;
using Quaver.Shared.Screens.MultiplayerLobby.UI.Dialogs;
using Quaver.Shared.Screens.MultiplayerLobby.UI.Filter;
using Quaver.Shared.Screens.V2.MultiplayerLobby.UI;
using Wobble.Bindables;
using Wobble.Graphics.UI.Dialogs;

namespace Quaver.Shared.Screens.V2.MultiplayerLobby
{
    /// <summary>
    ///     Owns the live lobby list, search/filter state, and multiplayer join/create actions for V2.
    /// </summary>
    internal sealed class MultiplayerLobbyState : IDisposable
    {
        private static readonly Random Rng = new Random();

        private readonly ConcurrentQueue<LobbyEvent> PendingEvents = new ConcurrentQueue<LobbyEvent>();
        private readonly List<MultiplayerGame> AllGames = new List<MultiplayerGame>();
        private readonly List<MultiplayerGame> FilteredGames = new List<MultiplayerGame>();

        private OnlineClient SubscribedClient { get; set; } = null!;
        private bool FilterDirty { get; set; }
        private bool ResetScrollPending { get; set; }
        private bool Started { get; set; }
        private bool Disposed { get; set; }

        internal Bindable<string> SearchQuery { get; } = new Bindable<string>(string.Empty) { Value = string.Empty };

        internal Bindable<MultiplayerGame> SelectedGame { get; } = new Bindable<MultiplayerGame>(null!);

        internal IReadOnlyList<MultiplayerGame> VisibleGames => FilteredGames;

        internal int Revision { get; private set; }

        internal bool PreserveScroll { get; private set; } = true;

        internal MultiplayerLobbyState()
        {
            SearchQuery.ValueChanged += OnSearchQueryChanged;
            if (ConfigManager.MultiplayerLobbyRulesetType != null)
            {
                ConfigManager.MultiplayerLobbyRulesetType.ValueChanged += OnRulesetChanged;
                ConfigManager.MultiplayerLobbyGameModeType.ValueChanged += OnGameModeChanged;
                ConfigManager.MultiplayerLobbyMapStatusType.ValueChanged += OnMapStatusChanged;
                ConfigManager.MultiplayerLobbyVisibilityType.ValueChanged += OnVisibilityChanged;
            }

            OnlineManager.Status.ValueChanged += OnConnectionStatusChanged;
        }

        internal void Start()
        {
            if (Started || Disposed)
                return;

            Started = true;
            SubscribeClient();
            OnlineManager.MultiplayerGames?.Clear();
            OnlineManager.Client?.JoinLobby();
            RebuildFilteredGames(preserveScroll: false);
        }

        internal void Update()
        {
            if (Disposed)
                return;

            if (!ReferenceEquals(SubscribedClient, OnlineManager.Client))
                SubscribeClient();

            var changed = false;
            var preserveScroll = !ResetScrollPending;

            while (PendingEvents.TryDequeue(out var lobbyEvent))
            {
                switch (lobbyEvent.Kind)
                {
                    case LobbyEventKind.GameUpdated:
                        if (lobbyEvent.Game != null)
                        {
                            ApplyGameUpdate(lobbyEvent.Game);
                            changed = true;
                        }
                        break;
                    case LobbyEventKind.GameDisbanded:
                        if (ApplyGameDisbanded(lobbyEvent.GameId))
                            changed = true;
                        break;
                    case LobbyEventKind.ClearAll:
                        if (AllGames.Count > 0 || SelectedGame.Value != null)
                        {
                            AllGames.Clear();
                            SelectedGame.Value = null!;
                            changed = true;
                            preserveScroll = false;
                        }
                        break;
                    case LobbyEventKind.RejoinLobby:
                        AllGames.Clear();
                        SelectedGame.Value = null!;
                        OnlineManager.MultiplayerGames?.Clear();
                        OnlineManager.Client?.JoinLobby();
                        changed = true;
                        preserveScroll = false;
                        break;
                }
            }

            if (changed || FilterDirty)
            {
                FilterDirty = false;
                ResetScrollPending = false;
                RebuildFilteredGames(preserveScroll);
            }
        }

        internal void SelectGame(MultiplayerGame game)
        {
            if (ReferenceEquals(SelectedGame.Value, game))
                return;

            SelectedGame.Value = game;
        }

        internal static void JoinGame(MultiplayerGame game, bool spectating = false)
        {
            if (game == null)
                return;

            if (spectating)
            {
                var isContributor = OnlineManager.Self?.OnlineUser?.UserGroups.HasFlag(UserGroups.Contributor) == true;
                if (!(OnlineManager.IsDonator || isContributor))
                {
                    NotificationManager.Show(NotificationLevel.Warning,
                        MultiplayerLobbyLocalization.Get("SpectateDonatorRequired"));
                    return;
                }
            }

            if (game.HasPassword)
                DialogManager.Show(new JoinPasswordGameV2Dialog(game, spectating));
            else
                DialogManager.Show(new JoinGameDialog(game, null!, false, spectating));
        }

        internal void QuickMatch()
        {
            var openGames = AllGames
                .Where(x => !x.HasPassword && (x.PlayerIds?.Count ?? 0) < x.MaxPlayers)
                .ToList();

            if (openGames.Count == 0)
            {
                NotificationManager.Show(NotificationLevel.Warning,
                    MultiplayerLobbyLocalization.Get("NoAvailableOpenGames"));
                return;
            }

            DialogManager.Show(new JoinGameDialog(openGames[Rng.Next(openGames.Count)]));
        }

        internal static void OpenCreateGameDialog() => DialogManager.Show(new CreateMultiplayerGameDialog());

        internal static void ViewMatchHistory(MultiplayerGame game)
        {
            if (game != null)
                BrowserHelper.OpenURL($"https://quavergame.com/multiplayer/game/{game.GameId}");
        }

        private void SubscribeClient()
        {
            UnsubscribeClient();
            SubscribedClient = OnlineManager.Client;
            if (SubscribedClient == null)
                return;

            SubscribedClient.OnMultiplayerGameInfoReceived += OnMultiplayerGameInfoReceived;
            SubscribedClient.OnGameDisbanded += OnGameDisbanded;
        }

        private void UnsubscribeClient()
        {
            if (SubscribedClient == null)
                return;

            SubscribedClient.OnMultiplayerGameInfoReceived -= OnMultiplayerGameInfoReceived;
            SubscribedClient.OnGameDisbanded -= OnGameDisbanded;
            SubscribedClient = null!;
        }

        private void ApplyGameUpdate(MultiplayerGame game)
        {
            var index = AllGames.FindIndex(x => x.Id == game.Id);
            if (index >= 0)
                AllGames[index] = game;
            else
                AllGames.Add(game);

            if (SelectedGame.Value != null && SelectedGame.Value.Id == game.Id)
                SelectedGame.Value = game;
        }

        private bool ApplyGameDisbanded(string gameId)
        {
            if (string.IsNullOrEmpty(gameId))
                return false;

            if (SelectedGame.Value?.Id == gameId)
                SelectedGame.Value = null!;

            return AllGames.RemoveAll(x => x.Id == gameId) > 0;
        }

        private void RebuildFilteredGames(bool preserveScroll)
        {
            FilteredGames.Clear();
            var query = SearchQuery.Value ?? string.Empty;
            foreach (var game in AllGames)
            {
                if (GameMeetsFilterRequirements(game, query))
                    FilteredGames.Add(game);
            }

            if (SelectedGame.Value != null)
            {
                var updatedSelected = FilteredGames.FirstOrDefault(x => x.Id == SelectedGame.Value.Id);
                if (!ReferenceEquals(updatedSelected, SelectedGame.Value))
                    SelectedGame.Value = updatedSelected!;
            }

            PreserveScroll = preserveScroll;
            Revision++;
        }

        internal static bool GameMeetsFilterRequirements(MultiplayerGame game, string query)
        {
            if (game == null)
                return false;

            return GameMeetsSearchRequirement(game, query)
                   && GameMeetsRulesetFilter(game)
                   && GameMeetsModeFilter(game)
                   && GameMeetsMapStatusFilter(game)
                   && GameMeetsRoomVisibilityRequirement(game);
        }

        private static bool GameMeetsSearchRequirement(MultiplayerGame game, string query)
        {
            if (string.IsNullOrEmpty(query))
                return true;

            var name = game.Name ?? string.Empty;
            var map = game.Map ?? string.Empty;
            return name.Contains(query, StringComparison.OrdinalIgnoreCase)
                   || map.Contains(query, StringComparison.OrdinalIgnoreCase);
        }

        private static bool GameMeetsRulesetFilter(MultiplayerGame game)
        {
            if (ConfigManager.MultiplayerLobbyRulesetType == null)
                return true;

            return ConfigManager.MultiplayerLobbyRulesetType.Value switch
            {
                MultiplayerLobbyRuleset.All => true,
                MultiplayerLobbyRuleset.FreeForAll => game.Ruleset == MultiplayerGameRuleset.Free_For_All,
                MultiplayerLobbyRuleset.Team => game.Ruleset == MultiplayerGameRuleset.Team,
                MultiplayerLobbyRuleset.BattleRoyale => game.Ruleset == MultiplayerGameRuleset.Battle_Royale,
                _ => true
            };
        }

        private static bool GameMeetsModeFilter(MultiplayerGame game)
        {
            if (ConfigManager.MultiplayerLobbyGameModeType == null)
                return true;

            return ConfigManager.MultiplayerLobbyGameModeType.Value switch
            {
                MultiplayerLobbyGameMode.All => true,
                MultiplayerLobbyGameMode.Keys4 => (GameMode) game.GameMode == GameMode.Keys4,
                MultiplayerLobbyGameMode.Keys7 => (GameMode) game.GameMode == GameMode.Keys7,
                _ => true
            };
        }

        private static bool GameMeetsMapStatusFilter(MultiplayerGame game)
        {
            if (ConfigManager.MultiplayerLobbyMapStatusType == null)
                return true;

            return ConfigManager.MultiplayerLobbyMapStatusType.Value switch
            {
                MultiplayerLobbyMapStatus.All => true,
                MultiplayerLobbyMapStatus.Imported => HasLocalMap(game),
                MultiplayerLobbyMapStatus.Uploaded => game.MapId != -1,
                MultiplayerLobbyMapStatus.Unsubmitted => game.MapId == -1,
                _ => true
            };
        }

        private static bool HasLocalMap(MultiplayerGame game)
        {
            if (game == null)
                return false;

            return (!string.IsNullOrEmpty(game.MapMd5) && MapManager.FindMapFromMd5(game.MapMd5) != null) ||
                   (!string.IsNullOrEmpty(game.AlternativeMd5) && MapManager.FindMapFromMd5(game.AlternativeMd5) != null);
        }

        private static bool GameMeetsRoomVisibilityRequirement(MultiplayerGame game)
        {
            if (ConfigManager.MultiplayerLobbyVisibilityType == null)
                return true;

            return ConfigManager.MultiplayerLobbyVisibilityType.Value switch
            {
                MultiplayerLobbyRoomVisibility.All => true,
                MultiplayerLobbyRoomVisibility.Open => !game.HasPassword,
                MultiplayerLobbyRoomVisibility.Full => (game.PlayerIds?.Count ?? 0) >= game.MaxPlayers,
                MultiplayerLobbyRoomVisibility.Password => game.HasPassword,
                _ => true
            };
        }

        private void MarkFilterDirty()
        {
            FilterDirty = true;
            ResetScrollPending = true;
        }

        private void OnMultiplayerGameInfoReceived(object? sender, MultiplayerGameInfoEventArgs args)
        {
            if (args?.Game != null)
                PendingEvents.Enqueue(LobbyEvent.Updated(args.Game));
        }

        private void OnGameDisbanded(object? sender, GameDisbandedEventArgs args)
        {
            if (!string.IsNullOrEmpty(args?.GameId))
                PendingEvents.Enqueue(LobbyEvent.Disbanded(args.GameId));
        }

        private void OnConnectionStatusChanged(object? sender, BindableValueChangedEventArgs<ConnectionStatus> args)
        {
            if (!Started)
                return;

            if (args.Value == ConnectionStatus.Connected)
                PendingEvents.Enqueue(LobbyEvent.Rejoin());
            else if (args.Value == ConnectionStatus.Disconnected)
                PendingEvents.Enqueue(LobbyEvent.Clear());
        }

        private void OnSearchQueryChanged(object? sender, BindableValueChangedEventArgs<string> args) => MarkFilterDirty();

        private void OnRulesetChanged(object? sender, BindableValueChangedEventArgs<MultiplayerLobbyRuleset> args) => MarkFilterDirty();

        private void OnGameModeChanged(object? sender, BindableValueChangedEventArgs<MultiplayerLobbyGameMode> args) => MarkFilterDirty();

        private void OnMapStatusChanged(object? sender, BindableValueChangedEventArgs<MultiplayerLobbyMapStatus> args) => MarkFilterDirty();

        private void OnVisibilityChanged(object? sender, BindableValueChangedEventArgs<MultiplayerLobbyRoomVisibility> args) => MarkFilterDirty();

        public void Dispose()
        {
            if (Disposed)
                return;

            Disposed = true;
            UnsubscribeClient();
            SearchQuery.ValueChanged -= OnSearchQueryChanged;
            if (ConfigManager.MultiplayerLobbyRulesetType != null)
            {
                ConfigManager.MultiplayerLobbyRulesetType.ValueChanged -= OnRulesetChanged;
                ConfigManager.MultiplayerLobbyGameModeType.ValueChanged -= OnGameModeChanged;
                ConfigManager.MultiplayerLobbyMapStatusType.ValueChanged -= OnMapStatusChanged;
                ConfigManager.MultiplayerLobbyVisibilityType.ValueChanged -= OnVisibilityChanged;
            }

            OnlineManager.Status.ValueChanged -= OnConnectionStatusChanged;
            SearchQuery.Dispose();
            SelectedGame.Dispose();
        }

        private enum LobbyEventKind
        {
            GameUpdated,
            GameDisbanded,
            ClearAll,
            RejoinLobby
        }

        private readonly struct LobbyEvent
        {
            public LobbyEventKind Kind { get; }
            public MultiplayerGame Game { get; }
            public string GameId { get; }

            private LobbyEvent(LobbyEventKind kind, MultiplayerGame game, string gameId)
            {
                Kind = kind;
                Game = game;
                GameId = gameId;
            }

            public static LobbyEvent Updated(MultiplayerGame game) => new LobbyEvent(LobbyEventKind.GameUpdated, game, null!);
            public static LobbyEvent Disbanded(string gameId) => new LobbyEvent(LobbyEventKind.GameDisbanded, null!, gameId);
            public static LobbyEvent Clear() => new LobbyEvent(LobbyEventKind.ClearAll, null!, null!);
            public static LobbyEvent Rejoin() => new LobbyEvent(LobbyEventKind.RejoinLobby, null!, null!);
        }
    }
}
