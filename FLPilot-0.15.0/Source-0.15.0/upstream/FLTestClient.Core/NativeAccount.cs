using System;
using System.Linq;

namespace FLTestClient;

/// <summary>Locally selected stock Freelancer account and an existing character.</summary>
public sealed class NativeAccount
{
    /// <summary>Stock client account name passed only to the same game's login routine.</summary>
    public string Account {get;}
    /// <summary>Existing test character to select without creating or renaming anything.</summary>
    public string Character {get;}

    /// <summary>Validates the format used by a stock client and an exact character name.</summary>
    public NativeAccount(string account, string character)
    {
        var pieces = account.Trim().Split('-');
        if(pieces.Length!=4 || pieces.Any(s=>s.Length!=8||!s.All(Uri.IsHexDigit)))
            throw new ArgumentException("Не найден ожидаемый формат MPAccountName оригинальной игры.");
        character=character.Trim();
        if(character.Length is <1 or >23 || character.Any(char.IsControl))
            throw new ArgumentException("Укажите точное имя существующего персонажа (до 23 символов).");
        Account=string.Join("-",pieces).ToLowerInvariant();
        Character=character;
    }
}
