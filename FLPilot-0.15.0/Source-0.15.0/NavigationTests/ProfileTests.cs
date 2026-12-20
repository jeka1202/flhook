using System.Text;
namespace FLTestClient;
public sealed partial class Bot
{
    internal static void RunProfileTests()
    {
        var dir=Directory.CreateTempSubdirectory();
        try{
            Bot Login(bool create=false,string key="abcde"){
                var b=new Bot(1,new BotOptions{ProfileDirectory=dir.FullName,Host="localhost",NamePrefix="LabPilot",AccountPrefix=key,AllowRegistration=create});
                b.SendLogin();
                if(b.State!=BotState.Failed)b.State=BotState.CharacterMenu;
                return b;
            }
            byte[] ListPacket(string id="",uint errors=0){
                var p=new PacketWriter(Ch.Server,ServerOp.CharacterInfo).U8((byte)(id==""?0:1));
                if(id!=""){
                    p.U16((ushort)id.Length).Bytes(Encoding.ASCII.GetBytes(id)).U8(0).U8(0).WideString("LabPilot01").WideString("");
                    for(int i=0;i<15;i++)p.U32(i==4?12345u:1u);
                    p.U8(0).U8(0).U8(0).U32(0);
                }
                return p.U32(errors).ToArray();
            }
            var b=Login();b.Dispatch(ListPacket());Require(!b.createAttempted&&b.State==BotState.Failed,"empty");
            b=Login(true);b.Dispatch(ListPacket("",1));Require(!b.createAttempted&&b.State==BotState.Failed,"save error");
            b=Login(true);b.Dispatch(ListPacket());Require(b.createAttempted,"explicit creation");
            for(int i=0;i<2;i++){
                b=Login();b.Dispatch(ListPacket("old.fl"));Require(b.State==BotState.Selecting&&b.Cash==12345,"reload");
            }
            b=Login(true);Require(!b.canCreate,"known account");b.Dispatch(ListPacket());Require(!b.createAttempted&&b.State==BotState.Failed,"missing known");
            b=Login(true,"other");Require(b.State==BotState.Failed,"changed account");
            b=Login();b.Dispatch(ListPacket("new.fl"));Require(b.State==BotState.Failed,"changed save");
            Console.WriteLine("Profiles passed: empty, save error, explicit creation, repeat load, missing known, changed account/file.");
        }finally{dir.Delete(true);}
    }
}
