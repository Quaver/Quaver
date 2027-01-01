using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quaver.Shared.Assets;
using Quaver.Shared.Graphics;
using Quaver.Shared.Helpers;
using Quaver.Shared.Online.API.News;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens.Menu.UI.Jukebox;
using Quaver.Shared.Skinning;
using Wobble.Assets;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Buttons;
using Wobble.Logging;
using Wobble.Managers;

namespace Quaver.Shared.Screens.Main.UI.News
{
    public class NewsPost : ImageButton
    {
        /// <summary>
        /// </summary>
        private static APIResponseNewsFeed NewsPosts { get; set; } = null!;

        private LoadingWheel Wheel { get; set; } = null!;

        /// <summary>
        /// </summary>
        private Container Container { get; set; } = null!;

        /// <summary>
        /// </summary>
        private Sprite Banner { get; set; } = null!;

        private SpriteTextPlus Title { get; set; } = null!;

        private SpriteTextPlus PublishedTime { get; set; } = null!;

        private SpriteTextPlus ShortText { get; set; } = null!;

        private Sprite HoverEffect { get; set; } = null!;

        public NewsPost() : base(UserInterface.BlankBox)
        {
            Image = SkinManager.Skin?.MainMenu?.NewsPanel ?? UserInterface.NewsPanel;

            Size = new ScalableVector2(484, 261);

            SetChildrenAlpha = true;

            CreateContainer();
            CreateLoadingWheel();

            Load();
        }

        public override void Update(GameTime gameTime)
        {
            if (!Visible)
                return;

            if (Banner != null && Banner.Animations.Count == 0)
            {
                Banner.Alpha = Alpha;
                Title.Alpha = Alpha;
                PublishedTime.Alpha = Alpha;
                ShortText.Alpha = Alpha;

                HoverEffect.Size = new ScalableVector2(Width - 4, Height - 4);
                HoverEffect.Alpha = IsHovered ? 0.35f : 0;
            }

            base.Update(gameTime);
        }

        /// <summary>
        /// </summary>
        private void CreateLoadingWheel()
        {
            Wheel = new LoadingWheel()
            {
                Parent = Container,
                Alignment = Alignment.MidCenter,
                Size = new ScalableVector2(40, 40),
                Alpha = 0
            };

            Wheel.FadeTo(1, Easing.Linear, 450);
        }

        private void CreateContainer() => Container = new Container()
        {
            Parent = this,
            Alignment = Alignment.MidCenter,
            Size = new ScalableVector2(Width - 4, Height - 4),
        };

        /// <summary>
        /// </summary>
        private void Load()
        {
            if (NewsPosts != null)
            {
                Initialize(NewsPosts);
                return;
            }

            ThreadScheduler.Run(() =>
            {
                try
                {
                    NewsPosts = new APIRequestNewsFeed().ExecuteRequest();
                    ScheduleUpdate(() => Initialize(NewsPosts));
                }
                catch (Exception e)
                {
                    Logger.Error(e, LogType.Runtime);

                    ScheduleUpdate(Hide);
                }
            });
        }

        private void Initialize(APIResponseNewsFeed newsFeed)
        {
            if (newsFeed?.Items == null || newsFeed.Items.Count == 0)
            {
                Hide();
                return;
            }

            var latestPost = newsFeed.Items.First();

            Wheel.ClearAnimations();
            Wheel.FadeTo(0, Easing.Linear, 450);

            CreateBanner(newsFeed.RecentPostBanner);
            CreateTitle(latestPost);
            CreatePublishedTime(latestPost);
            CreateShortText(latestPost);
            CreateHoverEffect();

            Clicked += (sender, args) => BrowserHelper.OpenURL(latestPost.Url);
            Hovered += (sender, args) => SkinManager.Skin?.SoundHover.CreateChannel().Play();
        }

        private void CreateBanner(Texture2D banner)
        {
            Banner = new Sprite
            {
                Parent = Container,
                Size = new ScalableVector2(Container.Width, 121),
                Alpha = 0,
                Image = banner ?? UserInterface.NoPreviewImage
            };

            Banner.FadeTo(1, Easing.Linear, 450);
        }

        private void CreateTitle(NewsFeedItem item)
        {
            Title = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold), item.Title, 20)
            {
                Parent = Container,
                X = 14,
                Y = Banner.Y + Banner.Height + 8,
                Tint = SkinManager.Skin?.MainMenu?.NewsTitleColor ?? ColorHelper.HexToColor("#45D6F5"),
                Alpha = 0
            };

            Title.TruncateWithEllipsis((int) Width - 60);
            Title.FadeTo(1, Easing.Linear, 450);
        }

        private void CreatePublishedTime(NewsFeedItem item)
        {
            PublishedTime = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold),
                LocalizationManager.Get("Screen_Main_Published", item.DatePublished.ToString("d")),
                16)
            {
                Parent = Container,
                X = Title.X,
                Y = Title.Y + Title.Height + 4,
                Tint = SkinManager.Skin?.MainMenu?.NewsDateColor ?? ColorHelper.HexToColor("#808080"),
                Alpha = 0
            };

            PublishedTime.FadeTo(1, Easing.Linear, 450);
        }

        private void CreateShortText(NewsFeedItem item)
        {
            ShortText = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold), item.ShortText, 16)
            {
                Parent = Container,
                X = Title.X,
                Y = PublishedTime.Y + PublishedTime.Height + 4,
                MaxWidth = Container.Width - 20,
                Alpha = 0,
                Tint = SkinManager.Skin?.MainMenu?.NewsTextColor ?? Color.White
            };

            ShortText.TruncateWithEllipsis((int) ShortText.MaxWidth * 3 - 100);
            ShortText.FadeTo(1, Easing.Linear, 450);
        }

        private void CreateHoverEffect() => HoverEffect = new Sprite
        {
            Parent = this,
            Alignment = Alignment.MidCenter,
            Size = new ScalableVector2(Width - 4, Height - 4),
            Alpha = 0
        };

        private void Hide()
        {
            ClearAnimations();
            Wheel?.ClearAnimations();

            IsClickable = false;
            Visible = false;
        }
    }
}
