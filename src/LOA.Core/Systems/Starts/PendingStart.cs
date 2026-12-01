using LOA.Services.Content;

namespace LOA.Systems.Starts
{
    /// <summary>
    /// The start the player chose on LOA's start screen, carried from the main menu into the new game. A featured or
    /// random start is decided on the screen (the random one as rolled); a custom start's picks are made once the
    /// game has started, so its choice is null.
    /// </summary>
    public sealed class PendingStart
    {
        public PendingStart(StartTemplate template, StartChoice? choice)
        {
            Template = template;
            Choice = choice;
        }

        public StartTemplate Template { get; }

        public StartChoice? Choice { get; }
    }
}
