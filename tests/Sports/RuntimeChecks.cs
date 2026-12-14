// Separately compiled diagnostic; never included in the playable plugin.
// SportsRuntimeChecks.path points at protected scratch outside the player folder.
// Each phase needs a full process restart.
using BepInEx;
using HarmonyLib;
using Planetbase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using UnityEngine;
using Module = Planetbase.Module;
using Object = UnityEngine.Object;

[BepInPlugin("local.planetbase.sports-checks", "Sports Runtime Checks", "1.0.0")]
[BepInDependency("local.planetbase.tweaks")]
public sealed class SportsRuntimeChecks : BaseUnityPlugin
{
    internal static string Scratch, Phase, RunId;
    internal static bool Enabled, Claimed, Running, Finished, SaveAllowed, EscDown, EscUp;
    private static BepInEx.Logging.ManualLogSource Log;
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    private static string SavePath { get { return Path.Combine(Scratch, Phase == "paid" ? "paid.sav" : "pending.sav"); } }
    private static float Points(Character c) {return (float)Field(Call(Mod("Fitness"),"For",c),"Points");}
    private static int Wins(Character c) {return ((int[])Field(Call(Mod("Fitness"),"For",c),"Wins")).Sum();}
    private static IEnumerator Capture(string name,Vector3 target,float distance, Quaternion? rotation=null)
    {
        var camera=CameraManager.getInstance().getTransform();
        camera.position=target+(rotation??Quaternion.identity)*new Vector3(distance*(rotation==null?.65f:.55f),distance*(rotation==null?1.22f:.76f),distance);
        camera.LookAt(target+Vector3.up*.94f);
        CameraManager.getInstance().setCameraTransform(new SimpleTransform(camera));
        for(int i=0;i<10;i++)yield return null;
        var nearby = (List<ConstructionComponent>)Field(typeof(ConstructionComponent),"mComponents");
        foreach(var room in nearby.Select(i=>i.getParentConstruction()).Distinct())
        {
            room.setRenderTop(false);
            if ((float)Field(room,"mTopAlpha")>0) Call(room,"updateTopRender",1f,true);
        }
        yield return null;
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(Scratch,name+"-"+RunId+".png"));
        for(int i=0;i<4;i++)yield return null;
    }
    private void Awake()
    {
        Log = Logger;
        var marker = Path.ChangeExtension(typeof(SportsRuntimeChecks).Assembly.Location, ".path");
        if (!File.Exists(marker)) return;
        Scratch = Path.GetFullPath(File.ReadAllText(marker).Trim());
        var player = Path.GetFullPath(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Planetbase"));
        if (!Directory.Exists(Scratch) || Scratch.StartsWith(player, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Use protected scratch outside player data.");
        Phase = File.ReadAllText(Path.Combine(Scratch, "phase.txt")).Trim();
        if (!new[] { "new", "reload", "paid", "old" }.Contains(Phase))
            throw new Exception("Unknown sports test phase.");
        if (Phase == "new" && File.Exists(SavePath))
            throw new Exception("Refusing to overwrite an existing fixture.");
        RunId = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", Culture);
        new Harmony("local.planetbase.sports-checks").PatchAll(typeof(SportsRuntimeChecks).Assembly);
        Enabled = true;
        Info("READY " + Phase);
    }
    private static Type Mod(string name) { return AccessTools.TypeByName("PlanetbaseTweaks." + name); }
    internal static object Field(object owner, string name)
    {
        return AccessTools.Field(owner as Type ?? owner.GetType(), name).GetValue(owner is Type ? null : owner);
    }
    private static void Set(object owner, string name, object value)
    {
        AccessTools.Field(owner as Type ?? owner.GetType(), name).SetValue(owner is Type ? null : owner, value);
    }
    private static object Call(object owner, string name, params object[] args)
    {
        return AccessTools.Method(owner as Type ?? owner.GetType(), name).Invoke(owner is Type ? null : owner, args);
    }
    internal new static void Info(string message)
    {
        Log.LogInfo(message);
        File.AppendAllText(Path.Combine(Scratch, "assertions-" + Phase + "-" + RunId + ".log"), message + "\n");
    }
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception("ASSERTION FAILED: " + message);
        Info("PASS " + message);
    }
    private static IEnumerator Execute(GameStateGame game)
    {
        float deadline = Time.realtimeSinceStartup + 90;
        while (CameraManager.getInstance().isCinematic() && Time.realtimeSinceStartup < deadline) yield return null;
        Check(!CameraManager.getInstance().isCinematic(), "landing/loading cinematic completed");
        TimeManager.getInstance().pause();
        var gui = (GameGui)Field(game,"mGameGui");
        var games = Field(Mod("ColonyGames"),"Current");
        var all = (List<ConstructionComponent>)Field(typeof(ConstructionComponent),"mComponents");
        var people = (List<Character>)Field(typeof(Character),"mCharacters");
        float day = EnvironmentManager.getInstance().getTime1Day();
        if (Phase == "old")
        {
            Check(people.OfType<Human>().All(c=>Points(c)==0),"old save loads with vanilla fitness");
            Check((float)Field(games,"Remaining")==0,"no meet created on old save");
        }
        else if (Phase == "reload")
        {
            var press = all.Single(c=>c.getComponentType().GetType().Name=="WeightBench");
            var user = people.Single(c=>c.getInteractionComponent()==press);
            var workout = user.getFirstInteraction();
            Check((float)Field(workout,"mTime")>15 && Points(user)>0,"active workout time and gains restored");
            Check((float)Field(games,"Remaining")>.4f && (float)Field(games,"Remaining")<.6f,"meet timer restored");
            Check(TechManager.getInstance().isAcquired(TechList.find("TechSportsScience")),"sports patent restored");
            foreach(var i in all) i.getParentConstruction().setPower(true);
            Call(games,"Advance",day);
            Info((string)Field(games,"LastResult"));
            Check(people.Sum(c=>Wins(c))==1,"one champion after reload");
            Call(games,"Advance",day*.5f);
            Check(people.Sum(c=>Wins(c))==1 && (float)Field(games,"Cooldown")>1,"no duplicate award and cooldown active");
            var winner=people.Single(c=>Wins(c)==1);
            Selection.clear();Selection.select(winner);
            var menu=(GuiMenuSystem)Field(game,"mMenuSystem");
            menu.setActionMenu();menu.getCurrentMenu().getItems().Last().invokeCallback();
            Check(gui.getWindow()!=null,"personal fitness opens from colonist menu");
            yield return Capture("champion",press.getPosition(),6);
            gui.setWindow(null);
            Call(Mod("SportsMenu"),"Open",all.Single(c=>c.getComponentType().GetType().Name=="SportsTerminal"));
            yield return Capture("results",press.getPosition(),8);
            gui.setWindow(null);
            yield return new WaitForEndOfFrame();
            SaveAllowed=true;
            try { game.saveGame(Path.Combine(Scratch,"paid.sav")); } finally { SaveAllowed=false; }
        }
        else if (Phase == "paid")
        {
            Check(people.Sum(c=>Wins(c))==1 && (float)Field(games,"Cooldown")>1,"title and cooldown restored");
            Check(Field(games,"Event").ToString()=="None" && (string)Field(games,"LastResult")!="","completed games stay completed");
            var host = all.Single(c=>c.getComponentType().GetType().Name=="SportsTerminal");
            var room = (Module)host.getParentConstruction();
            room.setPower(true);
            var environment = EnvironmentManager.getInstance();
            Action dawn = delegate {
                environment.setTimeOfDay(.99f);
                Call(games,"Advance",1f);
                environment.setTimeOfDay(0f);
                Call(games,"Advance",1f);
            };
            Check((bool)Field(games,"Automatic"),"automatic by default");
            dawn();
            Check(Field(games,"Event").ToString()=="None","cooldown blocks dawn");
            Call(games,"Advance",day*2);
            Check(Field(games,"Event").ToString()=="None","no daytime start");
            Call(Mod("SportsMenu"),"Open",host);
            Call(gui.getWindow().getRootItem().getChildren().OfType<GuiButtonItem>().First(),"callback");
            gui.setWindow(null);
            var xml = new XmlDocument();
            xml.LoadXml("<colony/>");
            Call(games,"Save",xml.DocumentElement);
            games = Call(Mod("ColonyGames"),"Read",xml.DocumentElement);
            dawn();
            Check(!(bool)Field(games,"Automatic") && Field(games,"Event").ToString()=="None","manual mode survives save and dawn");
            Set(games,"Automatic",true);
            host.setEnabled(false);
            dawn();
            host.setEnabled(true);
            Check(Field(games,"Event").ToString()=="None","disabled terminal skipped");
            dawn();
            Check(Field(games,"Event").ToString()=="Olympics","dawn chooses only eligible event");
            Call(games,"Advance",day);
            Call(games,"Advance",day*2);
            var extra = ConstructionComponent.create(room,ComponentTypeList.find<Treadmill>());
            extra.setPosition(room.getPosition());
            room.addComponent(extra);extra.onUserPlaced();extra.onBuilt();
            dawn();
            Check(Field(games,"Event").ToString()=="Running","rotation wraps to running");
            Call(games,"Advance",day);
            Call(games,"Advance",day*2);
            xml.LoadXml("<colony/>");
            Call(games,"Save",xml.DocumentElement);
            games = Call(Mod("ColonyGames"),"Read",xml.DocumentElement);
            dawn();
            Check(Field(games,"Event").ToString()=="Olympics","saved rotation skips unavailable events");
        }
        else
        {
            Call(Colony.getInstance(),"tick",0f);
            var dome = Module.create(people[0].getPosition()+new Vector3(28,0,0),2,ModuleTypeList.find<ModuleTypeMultiDome>());
            dome.setPositionY(TerrainGenerator.getInstance().getFloorHeight());
            dome.onUserPlaced(); dome.onBuilt(); dome.setPower(true); dome.getOxygenIndicator().setValue(1);
            var annexes = new[]{dome,dome,dome};
            for (int j=1;j<3;j++)
            {
                var room=Module.create(dome.getPosition()+new Vector3(-20,0,j*20),2,ModuleTypeList.find<ModuleTypeMultiDome>());
                room.setPositionY(TerrainGenerator.getInstance().getFloorHeight());
                room.onUserPlaced();room.onBuilt();room.setPower(true);room.getOxygenIndicator().setValue(1);
                annexes[j]=room;
            }
            foreach (var room in annexes) { room.setLightEnabled(true);room.updateLight(2f);room.setRenderTop(false);Call(room,"updateTopRender",1f,true); }
            var menu = (GuiMenuSystem)Field(game,"mMenuSystem");
            var tech = TechList.find("TechSportsScience");
            Check(tech.getValue()==750 && !TechManager.getInstance().isAcquired(tech),"750 coin patent initially locked");
            menu.setEditMenu(dome);
            Check(!menu.getCurrentMenu().getItems().Single(i=>i.getParameter()==ComponentTypeList.find("GravityChamber")).isEnabled(),
                "gravity chamber locked before patent");
            dome.setRenderTop(false); Call(dome,"updateTopRender",1f,true);
            yield return Capture("locked",dome.getPosition(),11);
            new ProductTech(tech).instantiate(Vector3.zero,1);
            menu.setEditMenu(dome);
            Check(ComponentTypeList.find("RecoveryPod")==null && ComponentTypeList.find("FitnessScanner")==null,
                "removed fixtures are not registered");
            var equipment = new Dictionary<string,ConstructionComponent>();
            var crew = new Dictionary<string,Character>();
            var names = new[]{"Treadmill","WeightBench","ClimbingWall","SportsTerminal","GravityChamber","ExerciseBike","YogaMat","PunchingBag","ExerciseBar"};
            Info("Radius "+dome.getRadius()+" length of day "+day);
            foreach (var name in names)
            {
                var type=ComponentTypeList.find(name);
                Check(menu.getCurrentMenu().getItems().Single(i=>i.getParameter()==type).isEnabled(),name+" menu enabled");
                File.WriteAllBytes(Path.Combine(Scratch,name+".png"),type.getIcon().EncodeToPNG());
                var room=annexes[equipment.Count/4];
                var item=ConstructionComponent.create(room,type);
                bool placed=false;
                for (float radius=room.getRadius();radius>.5f && !placed;radius-=.15f)
                    for (int i=0;i<96 && !placed;i++)
                    {
                        float angle=((equipment.Count%4+.5f)/4f+(i%2==0?1:-1)*(i/2)/96f)*Mathf.PI*2;
                        item.setPosition(room.getPosition()+new Vector3(radius*Mathf.Cos(angle),.1f,radius*Mathf.Sin(angle)));
                        placed=room.canPlaceComponent(item);
                    }
                Check(placed,name+" placement "+(item.getPosition()-room.getPosition()));
                room.addComponent(item);item.onUserPlaced();item.onBuilt();
                Check(item.isOperational(),name+" operational");
                equipment.Add(name,item);
            }
            yield return Capture("dome",dome.getPosition(),10);
            var host=equipment["SportsTerminal"];
            Check(!(bool)Call(games,"Start",host,Enum.Parse(Mod("Meet"),"Running")),"no running with one treadmill");
            menu.setMainMenu(); Selection.clear(); Selection.select(host); menu.setActionMenu();
            menu.getCurrentMenu().getItems().Last().invokeCallback();
            Check(gui.getWindow()!=null,"sports window opens");
            yield return Capture("terminal",host.getPosition(),6);
            Call(gui.getWindow().getRootItem().getChildren().OfType<GuiButtonItem>().First(),"callback");
            gui.getWindow().update();
            yield return Capture("terminal-auto-off",host.getPosition(),6);
            Call(gui.getWindow().getRootItem().getChildren().OfType<GuiButtonItem>().First(),"callback");
            gui.getWindow().update();
            var eventRows=gui.getWindow().getRootItem().getChildren().OfType<GuiRowItem>().ToList();
            ((GuiLabelItem)eventRows.Last().getChildren().First()).invokeCallback();
            Check(Field(games,"Event").ToString()=="Olympics","Olympics start from native callback");
            gui.setWindow(null);
            host.setEnabled(false);Call(games,"Advance",day);
            Check((float)Field(games,"Remaining")==1,"power pause");host.setEnabled(true);
            Selection.clear();menu.setEditMenu(dome);
            var sessions = new List<Interaction>();
            foreach (var name in names)
            {
                if(name=="SportsTerminal") continue;
                var room=equipment[name].getParentConstruction();
                var c=Character.create(SpecializationList.find<Worker>(),room.getPosition(),Location.Interior);
                Set(c,"mCurrentConstruction",room);
                crew[name]=c;
                foreach(var status in (Indicator[])Field(c,"mIndicators")) if(status!=null) status.setValue(1f);
                var item=equipment[name];
                var action=Interaction.create<InteractionComponentRestore>(c,item);
                Check(!action.update(17f),name+" workout at full morale");
                sessions.Add(action);
                Check(Points(c)>0,name+" fitness effect");
            }
            Check(people.OfType<Bot>().All(b=>Points(b)==0),"bots unchanged");
            for (int i=0; i<45; i++)
            {
                foreach(var s in sessions) s.update(.04f);
                yield return null;
            }
            foreach(var pair in crew)
            {
                var c=pair.Value;
                var model=c.getGameObject().transform.Find("Character Model");
                Info(pair.Key+" model "+model+" pose="+(model!=null && model.GetComponent("WorkoutPose")!=null)+" position "+c.getPosition());
            }
            Selection.clear();menu.setMainMenu();
            yield return Capture("training",dome.getPosition(),10);
            foreach(var name in names)
            {
                var item=equipment[name];
                Selection.clear();menu.setMainMenu();
                item.getParentConstruction().setRenderTop(false);Call(item.getParentConstruction(),"updateTopRender",1f,true);
                yield return Capture(name+"-close",item.getPosition(),3.9f,item.getSelectionModel().transform.rotation*Quaternion.Euler(0,name=="ClimbingWall"?180:0,0));
                foreach(var s in sessions) s.update(.122f);
            }
            var person=crew["WeightBench"];
            var stats=Call(Mod("Fitness"),"For",person);
            float speed=person.getMaxSpeed(), work=person.getWorkSpeed();
            Set(stats,"Points",90f);
            Check(Math.Abs(person.getMaxSpeed()/speed-1.15f)<.001 && Math.Abs(person.getWorkSpeed()/work-1.15f)<.001,"athletic speed bonuses");
            var sleep=((Indicator[])Field(person,"mIndicators"))[(int)CharacterIndicator.Sleep];
            Call(person,"updateIndicator",sleep,.1f,SignType.Sleep);
            Check(Math.Abs(sleep.getValue()-.915f)<.001,"athletic sleep loss reduced");
            Call(stats,"Tick",day);Check(Math.Abs(Points(person)-85)<.01,"one-day training decay");
            Call(games,"Advance",day*.5f);
            Check((int)AccessTools.Property(games.GetType(),"Entrants").GetValue(games,null)==3,"only qualifying workouts entered");
            yield return new WaitForEndOfFrame();
            SaveAllowed=true;
            try {game.saveGame(SavePath);} finally {SaveAllowed=false;}
            Check(File.Exists(SavePath),"partial save");
            var bar = Module.create(dome.getPosition()+new Vector3(-20,0,-15),1,ModuleTypeList.find<ModuleTypeBar>());
            bar.setPositionY(TerrainGenerator.getInstance().getFloorHeight());
            bar.onUserPlaced();bar.onBuilt();bar.setPower(true);bar.getOxygenIndicator().setValue(1);
            var screen = ConstructionComponent.create(bar,ComponentTypeList.find<VideoScreen>());
            screen.setPosition(bar.getPosition()+new Vector3(0,.1f,3));bar.canPlaceComponent(screen);
            bar.addComponent(screen);screen.onUserPlaced();screen.onBuilt();
            Call(Mod("SportsBroadcast"),"Update",games,5f);
            Check(Field(Mod("SportsBroadcast"),"graphic")!=null,"sports feed active on bar screen");
            var viewer=Character.create(SpecializationList.find<Worker>(),bar.getPosition(),Location.Interior);
            Set(viewer,"mCurrentConstruction",bar);
            var mood=((Indicator[])Field(viewer,"mIndicators"))[(int)CharacterIndicator.Morale];
            mood.setValue(.4f);
            var watch=Interaction.create<InteractionComponentRestore>(viewer,screen);
            watch.update(18);
            Check(Math.Abs(mood.getValue()-.5f)<.001,"double morale recovery during broadcast");
            yield return Capture("broadcast",screen.getPosition()+Vector3.up*1.5f,3.8f,screen.getSelectionModel().transform.rotation);
            host.setEnabled(false);Call(Mod("SportsBroadcast"),"Update",games,1f);
            Check(Field(Mod("SportsBroadcast"),"graphic")==null,"sports feed cleared");
            host.setEnabled(true);
            var idle=Character.create(SpecializationList.find<Worker>(),dome.getPosition(),Location.Interior);
            Set(idle,"mCurrentConstruction",dome);
            foreach (var status in (Indicator[])Field(idle,"mIndicators")) if(status!=null) status.setValue(1f);
            sessions[1].destroy();
            person.setPosition(dome.getPosition()+Vector3.right);
            var rule=new AiRuleWanderInterior();
            Check(rule.update(idle) && idle.getTargetComponent()==equipment["WeightBench"],"full morale volunteer selects free event equipment");
            Call(idle,"onReachedTarget");
            Check(idle.getInteractionComponent()==equipment["WeightBench"],"native arrival starts training with full morale");
            foreach(var room in annexes) room.setPower(true);
            TimeManager.getInstance().unpause();
            for(int n=0;n<35;n++) {foreach(var room in annexes) room.setPower(true);yield return null;}
            Check(Points(idle)>0,"automatic training earns fitness while simulation runs");
            yield return Capture("live",equipment["WeightBench"].getPosition(),4f,equipment["WeightBench"].getSelectionModel().transform.rotation);
            TimeManager.getInstance().pause();
        }
        Complete("ALL PASS " + Phase);
    }
    private static void Complete(string result)
    {
        if (Finished) return;
        Finished = true;
        Info(result);
        File.WriteAllText(Path.Combine(Scratch, "result-" + Phase + "-" + RunId + ".txt"), result);
        if (Claimed) Application.Quit();
    }
    internal static IEnumerator Guarded(GameStateGame game)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(Execute(game));
        while (stack.Count > 0 && !Finished)
        {
            object next = null;
            bool moved = false;
            Exception error = null;
            try { moved = stack.Peek().MoveNext(); if (moved) next = stack.Peek().Current; }
            catch (Exception ex) { error = ex; }
            if (error != null) { Complete("FAIL " + error); yield break; }
            if (!moved) { stack.Pop(); continue; }
            var nested = next as IEnumerator;
            if (nested != null) stack.Push(nested);
            else yield return next;
        }
    }
    internal static void StartAtTitle()
    {
        if (!Enabled || Claimed || Finished) return;
        Claimed = true;
        Info("CLAIMED test session at title");
        if (Phase == "new") GameManager.getInstance().setGameStateGameNew(711944, 0, false, null);
        else GameManager.getInstance().setGameStateGameLoad(
            Phase == "old" ? Path.Combine(Scratch, "old.sav") : SavePath, 0, null);
    }
}

[HarmonyPatch(typeof(GameStateTitle), "update")]
internal static class SportsChecksTitle
{
    private static void Postfix() { SportsRuntimeChecks.StartAtTitle(); }
}
[HarmonyPatch(typeof(Input), "get_anyKey")]
internal static class SportsChecksLoading
{
    private static void Postfix(ref bool __result)
    {
        if (SportsRuntimeChecks.Claimed && !SportsRuntimeChecks.Finished
            && GameManager.getInstance().getGameState() is GameStateGame
            && SportsRuntimeChecks.Field(GameManager.getInstance(), "mState").ToString() == "Waiting")
            __result = true;
    }
}
[HarmonyPatch(typeof(GameStateGame), "onStartUpdating")]
internal static class SportsChecksBegin
{
    private static void Prefix()
    {
        if (SportsRuntimeChecks.Claimed && SportsRuntimeChecks.Phase != "new")
            TimeManager.getInstance().pause();
    }
    private static void Postfix(GameStateGame __instance)
    {
        if (!SportsRuntimeChecks.Claimed || SportsRuntimeChecks.Running || SportsRuntimeChecks.Finished) return;
        SportsRuntimeChecks.Running = true;
        Object.FindObjectOfType<GameBehaviour>().StartCoroutine(SportsRuntimeChecks.Guarded(__instance));
    }
}
[HarmonyPatch(typeof(Input), "GetKeyDown", new[] { typeof(KeyCode) })]
internal static class SportsChecksEscDown
{
    private static void Postfix(KeyCode key, ref bool __result)
    {
        if (SportsRuntimeChecks.Claimed && !SportsRuntimeChecks.Finished && !SportsRuntimeChecks.EscDown
            && key == KeyCode.Escape && CameraManager.getInstance().getCinematic() is IntroCinemetic)
        { SportsRuntimeChecks.EscDown = true; __result = true; }
    }
}
[HarmonyPatch(typeof(Input), "GetKeyUp", new[] { typeof(KeyCode) })]
internal static class SportsChecksEscUp
{
    private static void Postfix(KeyCode key, ref bool __result)
    {
        if (SportsRuntimeChecks.Claimed && !SportsRuntimeChecks.Finished && SportsRuntimeChecks.EscDown
            && !SportsRuntimeChecks.EscUp && key == KeyCode.Escape)
        { SportsRuntimeChecks.EscUp = true; __result = true; }
    }
}
[HarmonyPatch(typeof(GameStateGame), "updateAutoSave")]
internal static class SportsChecksNoAutosave
{
    private static bool Prefix() { return !SportsRuntimeChecks.Claimed; }
}
[HarmonyPatch(typeof(GameStateGame), "saveGame")]
internal static class SportsChecksScratchSave
{
    private static bool Prefix(string path)
    {
        if (!SportsRuntimeChecks.Claimed) return true;
        return SportsRuntimeChecks.SaveAllowed && new[] { "pending.sav", "paid.sav" }.Any(
            name => String.Equals(Path.GetFullPath(path), Path.Combine(SportsRuntimeChecks.Scratch, name),
                StringComparison.OrdinalIgnoreCase));
    }
}
