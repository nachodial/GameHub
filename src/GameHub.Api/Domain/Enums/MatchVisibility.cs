namespace GameHub.Domain.Enums;

public enum MatchVisibility
{
    Public, //listada públicamente, cualquiera puede entrar
    Private, //no listada, solo se entra con invitación o con joinCode y password
    FriendsOnly //listada solo para amigos, cualquiera puede entrar
}