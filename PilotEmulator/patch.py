from pathlib import Path
p=Path('upstream/FLTestClient.Core/Bot.cs')
s=p.read_text(encoding='utf-8-sig')
def edit(a,b):
    global s
    assert s.count(a)==1,a
    s=s.replace(a,b)
edit('private bool createAttempted;', '''private bool createAttempted;
    private double checkAt;
    private int checks;''')
edit('createAttempted = true;', '''createAttempted = true;
        checks = 0;
        checkAt = Now + 1.5;''')
edit('Log(LogLevel.Error, "Bot.CreateFailed");','''return; // Tick waits for the server to publish the new character.''')
edit('''return; // Tick waits for the server to publish the new character.
            State = BotState.Failed;''','''// Do not create a second character while waiting.''')
edit('''        // CLoginMgr::CreateNewCharacter requests the list again if the answer was empty.
        Send(new PacketWriter(Ch.Client, ClientOp.RequestCharInfo));''','')
edit('if (respawnAt >= 0 && now >= respawnAt)','''if (State == BotState.CharacterMenu && createAttempted && now >= checkAt)
        {
            if (checks >= 2)
            {
                State = BotState.Failed;
                Logged?.Invoke(this, LogLevel.Error, "После двух проверок персонаж отсутствует. Проверьте журнал FLServer и параметры создания.");
            }
            else
            {
                checks++;
                checkAt = now + 3;
                Logged?.Invoke(this, LogLevel.Info, $"Проверка списка персонажей {checks}/2");
                Send(new PacketWriter(Ch.Client, ClientOp.RequestCharInfo));
            }
        }
        if (respawnAt >= 0 && now >= respawnAt)''')
edit('opt.Host, opt.Port, Account);','opt.Host, opt.Port, "***" + Account[^4..]);')
edit('SelectCharacter(mine);','createAttempted = false;\n            SelectCharacter(mine);')
p.write_text(s,encoding='utf-8')
