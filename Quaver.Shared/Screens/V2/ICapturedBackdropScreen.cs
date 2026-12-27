using Microsoft.Xna.Framework.Graphics;

namespace Quaver.Shared.Screens.V2
{
    /// <summary>
    ///     Implemented by V2 screens that render a captured snapshot of the outgoing screen
    ///     behind their own UI overlay.
    /// </summary>
    internal interface ICapturedBackdropScreen
    {
        /// <summary>
        ///     When true, skips the full-black fade-in transition when entering this screen so
        ///     the screen can fade its own overlay directly over the captured backdrop.
        /// </summary>
        bool SkipFadeInTransition { get; }

        /// <summary>
        ///     Receives ownership of the captured outgoing screen texture. The screen is
        ///     responsible for disposing it when destroyed.
        /// </summary>
        void SetCapturedBackdrop(RenderTarget2D backdrop);
    }
}
