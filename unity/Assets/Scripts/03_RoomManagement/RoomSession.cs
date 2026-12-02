public static class RoomSession
{
    public static string RoomId;
    public static string MapId;
    public static string UserId;
    public static int AvatarIndex;

    public static string AvatarId =>
        "avatar_" + AvatarIndex;

    public static void Clear()
    {
        RoomId = null;
        MapId = null;
        UserId = null;
        AvatarIndex = 0;
    }
}