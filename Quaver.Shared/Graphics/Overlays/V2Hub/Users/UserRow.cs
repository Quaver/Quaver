using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using Quaver.Server.Client.Enums;
using Quaver.Server.Client.Objects;
using Quaver.Server.Client.Structures;
using Quaver.Shared.Assets;
using Quaver.Shared.Graphics.Containers;
using Quaver.Shared.Online;
using Quaver.Shared.Screens.V2.Profile;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Input;
using Wobble.Managers;

namespace Quaver.Shared.Graphics.Overlays.V2Hub.Users;

public class UserRow : PoolableSprite<User>
{
    public override int HEIGHT { get; } = 80;

    private const double ProfilePrefetchDelay = 125;

    private RoundedButton Row {get; set;} = null!;
    private FlexContainer Layout { get; set; }
    private FlexContainer DetailsLayout { get; set; }
    private FlexContainer UserInfoLayout { get; set; }
    private FlexContainer NameLayout { get; set; }

    /// <summary>
    /// </summary>
    private SpriteAlphaMaskBlend Avatar { get; set; } = null!;

    /// <summary>
    /// </summary>
    private Sprite Flag { get; set; } = null!;

    /// <summary>
    /// </summary>
    private SpriteTextPlus Clan { get; set; } = null!;

    /// <summary>
    /// </summary>
    private SpriteTextPlus Username { get; set; } = null!;

    /// <summary>
    /// </summary>
    private MarqueeSpriteText Status { get; set; } = null!;

    /// <summary>
    /// </summary>
    private Sprite OnlineStatusIcon { get; set; } = null!;

    private bool PreviewMode { get; }

    private Color RowBackgroundColor { get; }

    private int AccentRequestVersion { get; set; }

    private double ProfileHoverTime { get; set; }

    private int PrefetchedUserId { get; set; } = -1;

    public event Action<User, RectangleF>? OnClick;
    
    public UserRow(PoolableScrollContainer<User> container, User item, int index, Color rowBackgroundColor, bool previewMode = false, float? width = null) 
        : base(container, item, index)
    {
        PreviewMode = previewMode;
        RowBackgroundColor = rowBackgroundColor;
        Size = new ScalableVector2(width ?? container.Width, HEIGHT);
        
        CreateRow();
        
        CreateAvatar();
        CreateDetailsLayout();
        CreateUserInfoLayout();
        CreateFlag();
        CreateNameLayout();
        CreateClan();
        CreateUsername();
        CreateStatus();
        CreateOnlineStatusIcon();

        Layout!.RefreshLayout();
        DetailsLayout!.RefreshLayout();
        UserInfoLayout!.RefreshLayout();
        NameLayout!.RefreshLayout();

        if (!PreviewMode)
            SteamManager.SteamUserAvatarLoaded += OnSteamUserAvatarLoaded;
    }

    public override void UpdateContent(User item, int index)
    {
        Item = item;
        Index = index;
        ProfileHoverTime = 0;
        PrefetchedUserId = -1;
        var accentRequestVersion = ++AccentRequestVersion;

        ScheduleUpdate(() =>
        {
            if (IsDisposed || accentRequestVersion != AccentRequestVersion)
                return;

            var steamId = (ulong)item.OnlineUser.SteamId;

            Status.ResetPosition();
            Avatar.ClearAnimations();

            if (item.OnlineUser.UserGroups.HasFlag(UserGroups.Bot))
            {
                Avatar.Image = Avatar.PerformBlend(UserInterface.QuaverIcon, UserInterface.HubOnlineAvatarMask);
                Avatar.Alpha = 1;
            }
            else if (PreviewMode)
            {
                Avatar.Image = UserInterface.UnknownAvatar;
                Avatar.Alpha = 1;
            }
            else
            {
                var avatarTexture = TryGetAvatar(steamId);
                if (avatarTexture != null)
                {
                    Avatar.Image = Avatar.PerformBlend(avatarTexture, UserInterface.HubOnlineAvatarMask);
                    Avatar.Alpha = 1;
                }
                else
                {
                    Avatar.Alpha = 0;
                    SteamManager.SendAvatarRetrievalRequest(steamId);
                }
            }

            if (!item.HasUserInfo)
            {
                Clan.Visible = false;
                Clan.Text = "";
                Username.Text = $"Loading (#{item.OnlineUser.Id})...";
                Username.Tint = Color.White;
                Flag.Region = Flags.GetRegion("XX");
                SetStatusText("Idle");
            }
            else
            {
                var clanTag = item.OnlineUser.ClanTag;
                var hasClan = !string.IsNullOrEmpty(clanTag);

                Clan.Visible = hasClan;
                Clan.Text = hasClan ? $"[{clanTag}] " : "";
                var clanColor = item.OnlineUser.ClanAccentColor;
                Clan.Tint = clanColor != null ? ColorHelper.FromHex(clanColor) : Color.White;

                Username.Text = item.OnlineUser.Username;
                Username.Tint = Color.White;
                Flag.Region = Flags.GetRegion(item.OnlineUser.CountryFlag);
                
                DetailsLayout.RefreshLayout();
                NameLayout.RefreshLayout();
            }

            UpdatePresence();

            if (!PreviewMode && item.HasUserInfo)
                RequestProfileAccent(item.OnlineUser.Id, accentRequestVersion);
        });
    }

    private void RequestProfileAccent(int userId, int requestVersion)
    {
        if (userId <= 0)
            return;

        ProfileViewerDataCache.GetApiDataAsync(userId).ContinueWith(task => ScheduleUpdate(() =>
        {
            if (IsDisposed || requestVersion != AccentRequestVersion || Item?.OnlineUser?.Id != userId)
                return;

            Username.Tint = task.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? task.Result?.Accent?.Readable ?? Color.White : Color.White;
        }));
    }

    public override void Update(GameTime gameTime)
    {
        if (!PreviewMode && Row.IsHovered && Item?.HasUserInfo == true)
        {
            var userId = Item.OnlineUser.Id;
            if (PrefetchedUserId != userId)
            {
                ProfileHoverTime += gameTime.ElapsedGameTime.TotalMilliseconds;
                if (ProfileHoverTime >= ProfilePrefetchDelay)
                {
                    PrefetchedUserId = userId;
                    ProfileViewerDataCache.Prefetch(Item);
                }
            }
        }
        else
        {
            ProfileHoverTime = 0;
        }

        base.Update(gameTime);
    }

    private void CreateRow()
    {
        Row = new ViewportRoundedButton(Container)
        {
            Parent = this,
            Size = new ScalableVector2(Width, 70),
            CornerRadius = SkinV2BorderRadiusConfig.Normal,
            Tint = RowBackgroundColor,
            PerformHoverFade = false
        };
        Row.Hovered += (s, e) => Row.Tint = ColorHelper.FromHex("#3D4B64");
        Row.LeftHover += (s, e) => Row.Tint = RowBackgroundColor;

        Row.Clicked += (s, e) => OnClick?.Invoke(Item, Row.ScreenRectangle);
        Row.RightClicked += (s, e) => OnClick?.Invoke(Item, Row.ScreenRectangle);

        Layout = new FlexContainer
        {
            Parent = Row,
            Position = new ScalableVector2(0, 0),
            Size = new ScalableVector2(Row.Width, Row.Height),
            Direction = FlexDirection.Row,
            AlignItems = FlexAlignItems.Center,
            ColumnGap = 10
        };
    }
    private void CreateAvatar()
    {
        Avatar = new SpriteAlphaMaskBlend
        {
            Parent = Layout,
            Size = new ScalableVector2(70, 70),
            Image = UserInterface.UnknownAvatar,
            Alpha = 0,
            UsePreviousSpriteBatchOptions = true
        };

        Layout.SetItemOptions(Avatar, new FlexItemOptions { Basis = Avatar.Width, Shrink = 0 });
    }
    private void CreateDetailsLayout()
    {
        DetailsLayout = new FlexContainer
        {
            Parent = Layout,
            Size = new ScalableVector2(Layout.Width - Avatar.Width - 10, Row.Height - 11),
            Direction = FlexDirection.Column,
            JustifyContent = FlexJustifyContent.Center,
            AlignItems = FlexAlignItems.Stretch,
            RowGap = 10
        };
        Layout.SetItemOptions(DetailsLayout, new FlexItemOptions
        {
            Basis = 0,
            Grow = 1,
            AlignSelf = FlexAlignSelf.FlexEnd
        });
    }
    private void CreateUserInfoLayout()
    {
        UserInfoLayout = new FlexContainer
        {
            Parent = DetailsLayout,
            Size = new ScalableVector2(DetailsLayout.Width, 24),
            Position = new ScalableVector2(0, 10),
            Direction = FlexDirection.Row,
            AlignItems = FlexAlignItems.Center,
            ColumnGap = 5
        };
        DetailsLayout.SetItemOptions(UserInfoLayout, new FlexItemOptions { Basis = 10, Shrink = 0 });
    }
    private void CreateFlag()
    {
        Flag = new Sprite
        {
            Parent = UserInfoLayout,
            Size = new ScalableVector2(24, 24),
            Region = Flags.GetRegion("XX"),
            UsePreviousSpriteBatchOptions = true
        };
        UserInfoLayout.SetItemOptions(Flag, new FlexItemOptions { Basis = Flag.Width, Shrink = 0 });
    }
    private void CreateNameLayout()
    {
        NameLayout = new FlexContainer
        {
            Parent = UserInfoLayout,
            Size = new ScalableVector2(UserInfoLayout.Width - Flag.Width - 5, UserInfoLayout.Height),
            Position = new ScalableVector2(0, 10),
            Direction = FlexDirection.Row,
            AlignItems = FlexAlignItems.Center
        };

        UserInfoLayout.SetItemOptions(NameLayout, new FlexItemOptions { Basis = 0, Grow = 1 });
    }
    private void CreateClan()
    {
        Clan = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterBold), "", 22)
        {
            Parent = NameLayout,
            UsePreviousSpriteBatchOptions = true
        };

        NameLayout.SetItemOptions(Clan, new FlexItemOptions { Shrink = 0 });
    }
    private void CreateUsername()
    {
        Username = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterBold), "Loading...", 22)
        {
            Parent = NameLayout,
            UsePreviousSpriteBatchOptions = true
        };
    }
    private void CreateStatus()
    {
        Status = new MarqueeSpriteText(FontManager.GetWobbleFont(Fonts.InterBold), "Idle", 18, DetailsLayout.Width - 50)
        {
            Parent = DetailsLayout,
            IsActive = false,
            UsePreviousSpriteBatchOptions = true,
        };
        Status.TextSprite.Tint = ColorHelper.FromHex("#a6a6a6");
        Row.Hovered += (s, e) => Status.IsActive = true;
        Row.LeftHover += (s, e) => Status.IsActive = false;
        
        DetailsLayout.SetItemOptions(Status, new FlexItemOptions { Shrink = 0, AlignSelf =  FlexAlignSelf.FlexStart });
    }
    private void CreateOnlineStatusIcon()
    {
        OnlineStatusIcon = new Sprite
        {
            Parent = Avatar,
            Alignment = Alignment.BotRight,
            Size = new ScalableVector2(18, 18),
            Position = new ScalableVector2(-1, -1),
            UsePreviousSpriteBatchOptions = true,
            Image = UserInterface.HubOnlineIconV2,
        };
        OnlineStatusIcon.SpriteBatchOptions = RoundedRectShader.CreateScissorSafeOptions();
    }

    private void UpdatePresence()
    {
        if (PreviewMode)
        {
            OnlineStatusIndicator.SetOnline(OnlineStatusIcon, true);
            UpdateUserStatus();
            return;
        }

        var online = Item?.OnlineUser != null && OnlineManager.Connected && OnlineManager.OnlineUsers.ContainsKey(Item.OnlineUser.Id);
        OnlineStatusIndicator.SetOnline(OnlineStatusIcon, online);

        if (online)
            UpdateUserStatus();
        else
            SetStatusText("Offline");
    }

    public void OnStatusUpdate(UserClientStatus status)
    {
        Item.CurrentStatus = status;
        UpdatePresence();
        DetailsLayout.RefreshLayout();
    }
    private void UpdateUserStatus()
    {
        var status = Item.CurrentStatus;

        switch (status.Status)
        {
            case ClientStatus.InMenus:
                SetStatusText("Idle");
                break;
            case ClientStatus.Selecting:
                SetStatusText("Selecting a Song");
                break;
            case ClientStatus.Playing:
                SetStatusText($"Playing {status.Content}");
                break;
            case ClientStatus.Paused:
                SetStatusText("Paused in Gameplay");
                break;
            case ClientStatus.Watching:
                SetStatusText($"Watching {status.Content}");
                break;
            case ClientStatus.Editing:
                SetStatusText($"Editing {status.Content}");
                break;
            case ClientStatus.InLobby:
                SetStatusText("Finding a Multiplayer Game");
                break;
            case ClientStatus.Multiplayer:
                SetStatusText("Playing Multiplayer");
                break;
            case ClientStatus.Listening:
                SetStatusText($"Listening to {status.Content}");
                break;
            default:
                SetStatusText("Idle");
                break;
        }
    }

    private void SetStatusText(string text)
    {
        if (Status.TextSprite.Text == text)
            return;

        Status.TextSprite.Text = text;
        Status.ResetPosition();
    }

    private Texture2D TryGetAvatar(ulong steamId)
    {
        if (SteamManager.UserAvatarsLarge.TryGetValue(steamId, out var texture) && texture != UserInterface.UnknownAvatar)
            return texture;

        if (SteamManager.UserAvatars.TryGetValue(steamId, out texture))
            return texture;

        return null!;
    }
    private void OnSteamUserAvatarLoaded(object? sender, SteamAvatarLoadedEventArgs e)
    {
        AddScheduledUpdate(() =>
        {
            if (IsDisposed || Item.OnlineUser.UserGroups.HasFlag(UserGroups.Bot) || e.SteamId != (ulong)Item.OnlineUser.SteamId)
                return;
            
            GameBase.Game.ScheduleRenderTargetDraw(() =>
            {
                if (IsDisposed || Item.OnlineUser.UserGroups.HasFlag(UserGroups.Bot) || e.SteamId != (ulong)Item.OnlineUser.SteamId)
                    return;

                var texture = TryGetAvatar(e.SteamId);
                if (texture == null)
                    return;

                Avatar.Image = Avatar.PerformBlend(texture, UserInterface.HubOnlineAvatarMask);
                Avatar.Alpha = 1;
            });
        });
    }
    
    public override void Destroy()
    {
        if (!PreviewMode)
            SteamManager.SteamUserAvatarLoaded -= OnSteamUserAvatarLoaded;
        base.Destroy();
    }
    
    private sealed class ViewportRoundedButton : RoundedButton
    {
        private ScrollContainer Viewport { get; }

        public ViewportRoundedButton(ScrollContainer viewport) => Viewport = viewport;

        protected override bool IsMouseInClickArea() =>
            base.IsMouseInClickArea() &&
            GraphicsHelper.RectangleContains(Viewport.ScreenRectangle, MouseManager.CurrentState.Position);
    }
}
