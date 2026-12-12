// Standalone diagnostic. Only load a disposable save from the marker directory.
using BepInEx;
using HarmonyLib;
using Planetbase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using System.Xml;

[BepInPlugin("local.planetbase.oxygen-checks", "Oxygen Checks", "1.0.0")]
[BepInDependency("local.planetbase.tweaks")]
public sealed class OxygenRuntimeChecks : BaseUnityPlugin
{
    internal static bool Claimed, Running, Finished;
    private static string Scratch, RunId, Phase;
    private static BepInEx.Logging.ManualLogSource Log;
    private static string InputPath, SavePath;
    internal static bool Saving;
    private new static void Info(string message)
    {
        Log.LogInfo(message);
        File.AppendAllText(Path.Combine(Scratch, RunId + ".log"), message + "\n");
    }
    private void Awake()
    {
        Log = Logger;
        var marker = Path.ChangeExtension(typeof(OxygenRuntimeChecks).Assembly.Location, ".path");
        if (!File.Exists(marker)) return;
        Scratch = Path.GetFullPath(File.ReadAllText(marker).Trim());
        var player = Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Planetbase"));
        if (!Directory.Exists(Scratch) || Scratch.StartsWith(player, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Use protected scratch outside player data.");
        Phase = File.ReadAllText(Path.Combine(Scratch, "phase.txt")).Trim();
        if (!new[] { "early", "late", "haul", "resume", "finish", "reload" }.Contains(Phase)) throw new Exception("Unknown phase");
        SavePath = Path.Combine(Scratch, Phase=="haul" ? "partial.sav" : Phase=="resume" ? "building.sav" : "upgraded.sav");
        InputPath = Path.Combine(Scratch, Phase=="reload" ? "upgraded.sav" : Phase=="resume" ? "partial.sav"
            : Phase=="finish" ? "building.sav" : Phase=="early" ? "early.sav" : "late.sav");
        if (!File.Exists(InputPath) || (CanSave() && File.Exists(SavePath))) throw new Exception("Check scratch saves");
        RunId = Phase + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        new Harmony("local.planetbase.oxygen-checks").PatchAll(typeof(OxygenRuntimeChecks).Assembly);
        Info("READY " + RunId);
    }
    private static void Check(bool success, string label)
    {
        if (!success) throw new Exception(label);
        Info("PASS " + label);
    }
    private static GameGui gui;
    private static GuiMenuSystem menu;
    private static int Coins { get { return Resource.getTotalAmounts().getAmount(ResourceTypeList.find<Coins>()); } }
    private static readonly Type Upgrades = AccessTools.TypeByName("PlanetbaseTweaks.OxygenUpgrades");
    private static int Level(Module m) { return (int)AccessTools.Method(Upgrades, "Level").Invoke(null, new object[] { m }); }
    private static bool Queue(Module m, int n) { return (bool)AccessTools.Method(Upgrades, "Queue").Invoke(null, new object[] { m, n }); }
    private static int[] Inventory()
    {
        var totals = Resource.getTotalAmounts();
        return new[] { totals.getAmount(ResourceTypeList.find<Metal>()), totals.getAmount(ResourceTypeList.find<Bioplastic>()),
            totals.getAmount(ResourceTypeList.find<Semiconductors>()), Coins };
    }
    private static Resource Supply(Module m, ResourceType type, int i)
    {
        var offset = new Vector3(i%8-3, 0, i/8-3)*.65f;
        var crate = Resource.create(type, m.getPosition()+offset, Location.Interior);
        crate.setState(Resource.State.Idle);
        return crate;
    }
    private static void Select(Module m)
    {
        menu.setMainMenu(); Selection.clear(); Selection.select(m); menu.setActionMenu();
    }
    private static GuiButtonItem[] Open(Module m)
    {
        Select(m);
        menu.getCurrentMenu().getItems().Last().invokeCallback();
        if (gui.getWindow() == null || gui.getWindow().GetType().Name != "OxygenWindow") throw new Exception("Menu failed");
        return gui.getWindow().getRootItem().getChildren().OfType<GuiButtonItem>().ToArray();
    }
    private static void Click(GuiButtonItem b) { ((GuiDefinitions.Callback)Field(b, "mCallback"))(null); }
    private static IEnumerator Capture(string name)
    {
        for (int i=0; i<10; ++i) yield return null;
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, RunId + "-" + name + ".png"));
        for (int i=0; i<8; ++i) yield return null;
    }
    private static void CheckRating(Module m, int capacity)
    {
        Info("id=" + m.getId() + " level=" + Level(m) + " oxygen=" + m.getOxygenGeneration()
            + " grid=" + m.getPowerGeneration() + "/" + m.getWaterGeneration());
        Check(m.getOxygenGeneration() == capacity && m.getPowerGeneration() == -50*capacity
            && m.getWaterGeneration() == -50*capacity, "capacity and demand for " + capacity);
    }
    private static ResourceContainer Order(Module m)
    {
        return (ResourceContainer)AccessTools.Method(Upgrades,"Order").Invoke(null,new object[]{m});
    }
    private static string Ids(Module m)
    {
        return string.Join(",",Order(m).getResources().Select(r=>r.getId()).OrderBy(i=>i).Select(i=>i.ToString()).ToArray());
    }
    private static IEnumerator Save(GameStateGame game)
    {
        yield return new WaitForEndOfFrame();
        Saving=true;
        try { game.saveGame(SavePath); } finally { Saving=false; }
        Check(File.Exists(SavePath),"scratch colony saved");
    }
    private static float Work(Module m)
    {
        return (float)AccessTools.Method(Upgrades,"Work").Invoke(null,new object[]{m});
    }
    private static IEnumerator Haul(GameStateGame game, Module m)
    {
        var clock = TimeManager.getInstance();
        var people = (List<Character>)Field(typeof(Character),"mCharacters");
        var snapshot = Path.Combine(Scratch,"delivery.txt");
        string workFile=Path.Combine(Scratch,"work.txt");
        if (Phase=="haul")
        {
            var start = Inventory();
            var buttons = Open(m);
            Check(buttons[0].isEnabled(),"upgrade enabled during shortage");
            yield return Capture("order");
            Click(buttons[0]); Click(buttons[0]);
            Check(start.SequenceEqual(Inventory()) && !Queue(m,1) && Order(m)!=null,"one order with no immediate payment");
            Check(m.isAwaitingMaterials() && m.getBuildLocation()==Location.Interior && m.isBuilt(),"active interior job");
            CheckRating(m,30);
        }
        else if(Phase=="finish")
        {
            var saved=File.ReadAllLines(workFile);
            var job=m.getFirstInteraction() as InteractionBuild;
            Check(Ids(m)==saved[0] && Work(m)==float.Parse(saved[1],CultureInfo.InvariantCulture),"full order and work restored");
            Check(job!=null && job.getCharacter().getId().ToString()==saved[2] && m.isBuilt(),"builder restored without rebuilding shell");
            CheckRating(m,30);
        }
        else
        {
            var saved = File.ReadAllLines(snapshot);
            Check(Ids(m)==saved[1] && m.getPendingConstructionCosts().getTotalAmount()+Order(m).getResourceCount()==10,
                "partial delivery IDs and pending quantities restored");
            CheckRating(m,30);
            Check(people.Any(c=>c.getLoadedResource()!=null && c.getLoadedResource().getId().ToString()==saved[2]),
                "carried crate restored");
            for(int i=0;i<6;i++) Supply(m,ResourceTypeList.find<Semiconductors>(),i);
        }
        Selection.clear(); menu.setMainMenu();
        clock.setNormalSpeed(); clock.increaseSpeed(); clock.increaseSpeed(); clock.unpause();
        float limit=Time.realtimeSinceStartup+65, report=0;
        var carriers = new HashSet<int>();
        while (Level(m)==0 && Time.realtimeSinceStartup<limit)
        {
            var active = people.Where(c=>c.getTarget()!=null && c.getTarget().getSelectable()==m && c.isLoaded()).ToList();
            foreach(var c in active)
                if(carriers.Add(c.getId())) Info("Hauling " + c.GetType().Name + " #"+c.getId()+" crate #" + c.getLoadedResource().getId());
            if (Time.realtimeSinceStartup>=report)
            {
                Info("targets="+m.getTargeterCount()+" builder="+m.getFirstInteraction()+" work="+Work(m)+" delivered="+Ids(m)+" pending="+m.getPendingConstructionCosts());
                report=Time.realtimeSinceStartup+3;
            }
            if (Phase=="resume" && Work(m)>4)
            {
                clock.pause();
                float progress=Work(m);
                var job=(InteractionBuild)m.getFirstInteraction();
                var worker=job.getCharacter();
                Info("Active builder "+worker.getSpecialization().GetType().Name+" at "+worker.getPosition()+" relative "+(worker.getPosition()-m.getPosition())+" radius "+m.getRadius()+" work="+progress);
                Check(Order(m).getResourceCount()==10 && m.isBuilt() && !m.isAwaitingBuilder(),"one active builder, all crates held");
                CheckRating(m,30);
                File.WriteAllLines(workFile,new[]{Ids(m),progress.ToString("R",CultureInfo.InvariantCulture),worker.getId().ToString()});
                Open(m); yield return Capture("construction"); gui.setWindow(null);
                Check(Work(m)==progress,"pause freezes work");
                yield return Save(game);
                Selection.clear(); menu.setMainMenu();
                var cam=CameraManager.getInstance().getTransform();
                var point=worker.getPosition()+Vector3.up*.8f;
                cam.position=point+Vector3.up*4.5f+(worker.getPosition()-m.getPosition()).normalized*3+Vector3.right*2;
                cam.LookAt(point);
                CameraManager.getInstance().setCameraTransform(new SimpleTransform(cam));
                Construction.setRenderTops(false,true);
                clock.setNormalSpeed();clock.unpause();
                yield return Capture("builder");
                yield return Capture("builder-later");
                clock.pause();
                yield break;
            }
            if (Phase=="haul" && Order(m).getResourceCount()>0 && active.Count>0)
            {
                clock.pause();
                var carrier=active[0];
                File.WriteAllLines(snapshot,new[]{m.getId().ToString(),Ids(m),carrier.getLoadedResource().getId().ToString()});
                CheckRating(m,30);
                Open(m); yield return Capture("delivering"); gui.setWindow(null);
                yield return Save(game);
                yield break;
            }
            yield return null;
        }
        clock.pause();
        Check(Phase=="finish" && Level(m)==1 && Order(m)==null && !m.isAwaitingMaterials() && !m.anyInteractions(),"autonomous build finished exactly one level and released worker");
        CheckRating(m,45);
        yield return Capture("completed");
    }
    // Controlled arrivals cover high-cost levels without hundreds of full trips.
    private static readonly AiRuleDropConstructionMaterials Drop = new AiRuleDropConstructionMaterials();
    private static Resource Carry(Module m, Character c, ResourceType type)
    {
        var crate = Supply(m,type,0);
        c.loadResource(crate);
        c.startWalking(new Target(m,m.getPosition()),(Selectable)null);
        return crate;
    }
    private static Interaction BeginWork(Module m, Character worker)
    {
        Vector3 direction;
        var point=m.getBuildTarget(m.getPosition()+Vector3.right,out direction);
        worker.setPosition(point);
        worker.setDirection(direction);
        worker.startWalking(new Target(m,m.getPosition()),(Selectable)null);
        if(!new AiRuleBuild().update(worker)) throw new Exception("Builder not admitted");
        return worker.getFirstInteraction();
    }
    private static IEnumerator Levels(GameStateGame game, Module large, Module small, Module other)
    {
        var types = new ResourceType[]{ResourceTypeList.find<Metal>(), ResourceTypeList.find<Bioplastic>(), ResourceTypeList.find<Semiconductors>()};
        var carrier = Character.create(SpecializationList.find<Carrier>(),large.getPosition(),Location.Interior);
        var engineer = Character.create(SpecializationList.find<Engineer>(),large.getPosition(),Location.Interior);
        var constructor = Character.create(SpecializationList.find<Constructor>(),large.getPosition(),Location.Interior);
        int[] initial=Inventory();
        int before=Module.getOverallOxygenGeneration();
        CheckRating(small,20); CheckRating(large,30); CheckRating(other,30);
        var buttons = Open(large);
        Click(buttons.Last());
        Check(!gui.isWindowVisible() && Order(large)==null && initial.SequenceEqual(Inventory()),"close makes no order");
        Check(!Queue(large,2) && !Queue(other.getLinks().SelectMany(l=>l.getLinks()).OfType<Module>()
            .First(m=>!(m.getModuleType() is ModuleTypeOxygenGenerator)),1),"no skip or unrelated order");
        Click(Open(large).First());
        var returned=Carry(large,carrier,types[0]);
        Check(Drop.update(carrier) && returned.isEmbedded(),"delivered crate held");
        var moving=Carry(large,carrier,types[1]);
        var cancel=Open(large).First(); Click(cancel); Click(cancel);
        Check(Order(large)==null && !large.isAwaitingMaterials() && !returned.isEmbedded()
            && returned.getState()==Resource.State.Idle && !returned.isDestroyed(),"cancel releases same delivered crate");
        Check(!Drop.update(carrier) && carrier.getLoadedResource()==moving && !moving.isDestroyed(),"cancel leaves carried crate alone");
        carrier.unloadResource(Resource.State.Idle); carrier.setIdle();
        moving.destroy(); returned.destroy();
        foreach(var m in new[]{large,small})
        {
            carrier.setPosition(m.getPosition());
            int[] ratings = m==large ? new[]{30,45,60,80,100} : new[]{20,30,40,50,60};
            var cost = m==large ? new[]{5,3,2} : new[]{3,2,1};
            for (int i=0; i<4; i++)
            {
                var queue=Open(m).First(); Click(queue); Click(queue);
                Check(Order(m)!=null && !Queue(m,i+1) && Level(m)==i,"one pending order for level "+(i+1));
                CheckRating(m,ratings[i]);
                Check(!m.isAwaitingBuilder(),"construction blocked before delivery");
                if(i==0 && m==large)
                {
                    var traded=Carry(m,carrier,types[2]);
                    var trader=AccessTools.Field(typeof(Resource),"mTraderId"); trader.SetValue(traded,987654);
                    Check(!Drop.update(carrier) && carrier.getLoadedResource()==traded,"trade reservation preserved");
                    trader.SetValue(traded,-1); carrier.unloadResource(Resource.State.Idle); carrier.setIdle(); traded.destroy();
                }
                var receipts=new List<Resource>();
                for (int n=0; n<3; n++)
                {
                    int count=cost[n]<<i;
                    if(m.getPendingConstructionCosts().getAmount(types[n])!=count) throw new Exception("bad cost");
                    for(int j=0;j<count;j++)
                    {
                        var crate=Carry(m,carrier,types[n]); receipts.Add(crate);
                        if(Level(m)!=i || !Drop.update(carrier) || carrier.isLoaded()) throw new Exception("bad hand-off");
                    }
                    if(n==0)
                    {
                        var extra=Carry(m,carrier,types[n]);
                        if(Drop.update(carrier) || carrier.getLoadedResource()!=extra) throw new Exception("took surplus");
                        carrier.unloadResource(Resource.State.Idle); carrier.setIdle(); extra.destroy();
                    }
                }
                Check(m.isAwaitingBuilder() && Work(m)==0 && Level(m)==i && receipts.All(r=>r.isEmbedded()),
                    "final delivery keeps full order pending");
                m.updateBuild(90);
                Check(Work(m)==0 && Level(m)==i,"unattended generator cannot progress");
                if (i==0 && m==large)
                {
                    Open(m); yield return Capture("awaiting"); gui.setWindow(null);
                    var invalid=Interaction.create<InteractionBuild>(carrier,m);
                    Check(invalid.update(90) && Work(m)==0 && m.isBuilt(),"carrier cannot build");
                    invalid.destroy();
                }
                var worker=i%2==0 ? engineer : constructor;
                var job=BeginWork(m,worker);
                Check(job is InteractionBuild && !m.isAwaitingBuilder() && m.isBuilt(),"one builder admitted");
                float seconds=15+5*i;
                Check(!job.update(3f/worker.getWorkSpeed()) && Mathf.Abs(Work(m)-3)<.01f,"work speed applied");
                if (i==0 && m==large)
                {
                    Open(m); yield return Capture("engineer"); gui.setWindow(null);
                    job.destroy();
                    Check(m.isAwaitingBuilder() && Mathf.Abs(Work(m)-3)<.01f,"interruption retains progress");
                    worker=constructor;
                    job=BeginWork(m,worker);
                }
                Check(!job.update((seconds-3.1f)/worker.getWorkSpeed()) && Level(m)==i,"previous capacity until last work step");
                CheckRating(m,ratings[i]);
                Check(job.update(.2f/worker.getWorkSpeed()),"construction completed at "+seconds+" work seconds");
                job.destroy();
                Check(Level(m)==i+1 && !m.isAwaitingMaterials() && Order(m)==null && receipts.All(r=>r.isDestroyed())
                    && initial.SequenceEqual(Inventory()),"all required crates consumed once, coins untouched");
                CheckRating(m,ratings[i+1]);
            }
            Check(Open(m).Length==1 && !Queue(m,5),"maximum enforced");
            if(m==large) yield return Capture("maximum");
            gui.setWindow(null);
        }
        Check(Module.getOverallOxygenGeneration()==before+110 && Level(other)==0,"colony totals and generator isolation");
        large.setPower(false); Check(large.getOxygenGeneration()==0,"blackout"); large.setPower(true);
        large.setHasWater(false); Check(large.getOxygenGeneration()==0,"water outage"); large.setHasWater(true);
        large.setEnabled(false); large.updatePowerGeneration(); large.updateWaterGeneration(); CheckRating(large,0);
        large.setEnabled(true); large.updatePowerGeneration(); large.updateWaterGeneration(); CheckRating(large,100);
        Selection.clear(); menu.setMainMenu();
        yield return Save(game);
        File.WriteAllLines(Path.Combine(Scratch,"inventory.txt"),Inventory().Select(n=>n.ToString()).ToArray());
        var doc = new XmlDocument(); doc.Load(SavePath);
        Check(doc.GetElementsByTagName("tweaks-oxygen-level").Count==2 && doc.GetElementsByTagName("tweaks-oxygen-deliveries").Count==0,
            "only installed levels saved after completion");
        Check(Queue(other,1),"queue cancellation test");
        carrier.setPosition(other.getPosition());
        var refund = new List<Resource>();
        for(int i=0;i<10;i++)
        {
            refund.Add(Carry(other,carrier,types[i<5 ? 0 : i<8 ? 1 : 2]));
            if (!Drop.update(carrier)) throw new Exception("failed cancellation delivery");
        }
        var interrupted=BeginWork(other,engineer);
        Check(!interrupted.update(2) && Work(other)>0,"construction underway before cancellation");
        Click(Open(other).First());
        Check(interrupted.update(30) && Work(other)==0 && Level(other)==0 && other.isBuilt()
            && refund.All(r=>!r.isDestroyed() && !r.isEmbedded() && r.getState()==Resource.State.Idle),
            "cancel construction stops work and returns all original crates");
        interrupted.destroy();
        Check(Queue(other,1),"queue before removal");
        carrier.setPosition(other.getPosition());
        var salvage=Carry(other,carrier,types[0]);
        Check(Drop.update(carrier),"delivery before removal");
        other.destroy();
        Check(!salvage.isDestroyed() && !salvage.isEmbedded() && salvage.getState()==Resource.State.Idle,
            "destroying a generator releases partial delivery");
    }
    private static IEnumerator Execute()
    {
        TimeManager.getInstance().pause();
        var game = (GameStateGame)GameManager.getInstance().getGameState();
        gui = (GameGui)Field(game,"mGameGui");
        menu = (GuiMenuSystem)Field(game,"mMenuSystem");
        var all = (List<Module>)Field(typeof(Module),"mModules");
        var gens = all.Where(m => m.isBuilt() && m.getModuleType() is ModuleTypeOxygenGenerator).ToList();
        Info("Colonists="+Character.getCountOfType<Colonist>()+" generators="+gens.Count+" coins="+Coins);
        for (int i=0; i<15; ++i) yield return null;
        var chips = ResourceTypeList.find<Semiconductors>();
        if (Phase != "reload") Check(gens.All(m => Level(m)==0), "old generators unmodified");
        if (Phase == "early")
        {
            var m = gens.First();
            for (int i=0; i<5; i++) Supply(m, ResourceTypeList.find<Metal>(), i);
            for (int i=5; i<8; i++) Supply(m, ResourceTypeList.find<Bioplastic>(), i);
            for (int i=8; i<10; i++) Supply(m, chips, i);
            int[] supplied = Inventory();
            Check(Open(m).Length == 1 && !Queue(m,1) && supplied.SequenceEqual(Inventory()), "early upgrade locked with ample supplies");
            yield return Capture("locked");
        }
        else
        {
            var small = gens.First(m=>m.getSizeIndex()==0);
            var large = gens.Where(m=>m.getSizeIndex()==1).OrderBy(m=>m.getOxygenIndicator().getValue()).First();
            var other = gens.First(m=>m!=large && m!=small);
            if (Phase=="resume" || Phase=="finish") large=gens.Single(m=>m.getId().ToString()==File.ReadAllLines(Path.Combine(Scratch,"delivery.txt"))[0]);
            var camera = CameraManager.getInstance().getTransform();
            camera.position = large.getPosition()+new Vector3(8,16,12);
            camera.LookAt(large.getPosition());
            CameraManager.getInstance().setCameraTransform(new SimpleTransform(camera));
            if (Phase == "reload")
            {
                Check(gens.Count(m=>Level(m)==4)==2 && Level(small)==4 && Level(large)==4,"saved levels on both sizes");
                Check(Inventory().SequenceEqual(File.ReadAllLines(Path.Combine(Scratch,"inventory.txt")).Select(int.Parse)),
                    "materials and coins preserved across reload");
                CheckRating(small,60); CheckRating(large,100); CheckRating(other,30);
                var doc = new XmlDocument();
                foreach (var xml in new[]{"<m/>","<m><tweaks-oxygen-level value='bad'/></m>","<m><tweaks-oxygen-level value='5'/></m>"})
                {
                    doc.LoadXml(xml);
                    AccessTools.Method(Upgrades,"Restore").Invoke(null,new object[]{small,doc.DocumentElement});
                    Check(Level(small)==0,"invalid or missing level defaults to zero");
                }
            }
            else if (Phase=="haul" || Phase=="resume" || Phase=="finish") yield return Haul(game,large);
            else yield return Levels(game,large,small,other);
        }
        Complete("ALL PASS "+Phase);
    }
    internal static object Field(object owner, string name)
    {
        return AccessTools.Field(owner as Type ?? owner.GetType(), name).GetValue(owner is Type ? null : owner);
    }
    private static void Complete(string result)
    {
        if (Finished) return;
        Finished = true;
        Info(result);
        if (Claimed) Application.Quit();
    }
    internal static IEnumerator Guarded()
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(Execute());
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
        if (Finished || Claimed) return;
        Claimed = true;
        Info("Loading scratch save");
        GameManager.getInstance().setGameStateGameLoad(InputPath, 0, null);
    }
    private static bool CanSave() { return Phase=="late" || Phase=="haul" || Phase=="resume"; }
    internal static bool AllowSave(string path)
    {
        return Saving && CanSave() && Path.GetFullPath(path) == SavePath;
    }
}
[HarmonyPatch(typeof(GameStateTitle), "update")]
internal static class OxygenChecksTitle
{
    private static void Postfix() { OxygenRuntimeChecks.StartAtTitle(); }
}
[HarmonyPatch(typeof(Input), "get_anyKey")]
internal static class OxygenChecksLoading
{
    private static void Postfix(ref bool __result)
    {
        if (OxygenRuntimeChecks.Claimed && !OxygenRuntimeChecks.Finished
            && GameManager.getInstance().getGameState() is GameStateGame
            && OxygenRuntimeChecks.Field(GameManager.getInstance(), "mState").ToString() == "Waiting")
            __result = true;
    }
}
[HarmonyPatch(typeof(GameStateGame), "onStartUpdating")]
internal static class OxygenChecksBegin
{
    private static void Prefix()
    {
        if (OxygenRuntimeChecks.Claimed)
            TimeManager.getInstance().pause();
    }
    private static void Postfix()
    {
        if (!OxygenRuntimeChecks.Claimed || OxygenRuntimeChecks.Running || OxygenRuntimeChecks.Finished) return;
        OxygenRuntimeChecks.Running = true;
        Object.FindObjectOfType<GameBehaviour>().StartCoroutine(OxygenRuntimeChecks.Guarded());
    }
}
[HarmonyPatch(typeof(GameStateGame), "updateAutoSave")]
internal static class OxygenNoAutoSave { private static bool Prefix() { return !OxygenRuntimeChecks.Claimed; } }
[HarmonyPatch(typeof(GameStateGame), "saveGame")]
internal static class OxygenNoSave
{
    private static bool Prefix(string path) { return !OxygenRuntimeChecks.Claimed || OxygenRuntimeChecks.AllowSave(path); }
}
