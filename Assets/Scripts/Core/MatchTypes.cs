using System;

namespace Takkyuu
{
    public enum MatchPhase { Ready, Serve, Rally, Point, Finished }

    public enum MatchEvent { None, Hit, Point }

    [Serializable]
    public class MatchState
    {
        public int turnId;
        public MatchPhase phase;
        public MatchEvent lastEvent;
        public bool eventByHost;
        public bool hostTurn;
        public int hostScore;
        public int guestScore;
        public int rally;
        public int maxRally;
        public float window;
        public int winScore;
        public float returnWindowSec;
        public float swingThreshold;
    }

    [Serializable]
    public class NetMessage
    {
        public const string Hello = "hello";
        public const string Full = "full";
        public const string State = "state";
        public const string Swing = "swing";
        public const string Miss = "miss";
        public const string Rematch = "rematch";
        public const string Ping = "ping";

        public string type;
        public int turnId;
        public float elapsed;
        public float strength;
        public MatchState state;
    }
}
