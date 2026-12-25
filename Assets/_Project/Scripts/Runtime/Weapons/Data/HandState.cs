namespace BowSimulator.Weapons
{
    public enum HandState
    {
        Empty = 0,
        WaitingForNewPress = 1,
        HoldingBow = 2,
        HoldingQuiver = 3,
        HoldingArrow = 4,
        HoldingEmbeddedArrow = 5,
        HoldingString = 6,
        ArrowNocked = 7,
        Drawing = 8
    }
}
