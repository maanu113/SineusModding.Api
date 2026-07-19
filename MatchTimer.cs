namespace SineusModding.Api
{
    /// <summary>Facade over the game's own run/session timer (SineusArena.SessionTimerService) - the same timer shown in the top-left HUD.</summary>
    public static class MatchTimer
    {
        public static bool TryGetElapsedSeconds(out float seconds)
        {
            try
            {
                SineusArena.SessionTimerService service = SineusArena.SessionTimerService.I;
                if (service == null)
                {
                    seconds = 0f;
                    return false;
                }
                seconds = service.ElapsedTime;
                return true;
            }
            catch
            {
                seconds = 0f;
                return false;
            }
        }

        public static string GetFormattedTime()
        {
            try
            {
                SineusArena.SessionTimerService service = SineusArena.SessionTimerService.I;
                return service == null ? "00:00" : service.FormattedTime;
            }
            catch
            {
                return "00:00";
            }
        }
    }
}
