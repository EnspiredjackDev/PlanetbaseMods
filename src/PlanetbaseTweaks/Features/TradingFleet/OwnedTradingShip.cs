using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml;
using UnityEngine;
using Module = Planetbase.Module;

namespace PlanetbaseTweaks
{
    // Saved by Ship.serializeAll. Keep this class name stable.
    internal sealed class OwnedTradingShip : MerchantShip
    {
        private const string FleetKey = "tweaks-fleet-id";
        private const string StyleKey = "tweaks-fleet-style";
        private const string DepartureKey = "tweaks-fleet-departure";
        private const string GearKey = "tweaks-fleet-gear";
        private const string PresentationKey = "tweaks-fleet-presentation";
        private static readonly FieldInfo TargetModule = AccessTools.Field(typeof(LandingShip), "mTargetModule");
        private static readonly FieldInfo GearDeployed = AccessTools.Field(typeof(LandingShip), "mGearDeployed");
        private static readonly MethodInfo SetEnginesActive =
            AccessTools.Method(typeof(LandingShip), "setEnginesActive");
        private int fleetId;
        private int style;
        private bool departureRequested;
        private bool portLost;
        private bool ended;
        private bool? restoredGear;
        private XmlNode restoredPresentation;
        private readonly List<QueuedClip> queuedClips = new List<QueuedClip>();
        private sealed class QueuedClip
        {
            internal string Name;
            internal AnimationState State;
        }

        // Cargo must use getId() for native Resource trader IDs.
        internal int FleetId { get { return fleetId; } }
        internal FleetShipState Fleet { get { return TradingFleet.Find(fleetId); } }
        internal Module TargetPort { get { return (Module)TargetModule.GetValue(this); } }

        public OwnedTradingShip() { }

        internal static int StyleCount
        {
            get { return ResourceList.getInstance().Ships.MerchantLarge.Length; }
        }

        internal static OwnedTradingShip CreateDocked(FleetShipState fleet, Module port)
        {
            return CreateOwned(fleet, port, true);
        }

        internal static OwnedTradingShip CreateLanding(FleetShipState fleet, Module port)
        {
            return CreateOwned(fleet, port, false);
        }

        private static OwnedTradingShip CreateOwned(FleetShipState fleet, Module port, bool docked)
        {
            if (fleet == null || !TradingFleet.Operational(port))
                throw new InvalidOperationException("An owned ship requires an operational Trading Port.");
            if (port.getTargeterCount() != 0)
                throw new InvalidOperationException("The Trading Port is occupied.");
            if (fleet.NativeShipId >= 0 && Ship.find(fleet.NativeShipId) != null)
                throw new InvalidOperationException("This fleet ship already has a native ship.");
            ValidateStyle(fleet.Style);

            // Ship's constructor registers this instance and allocates the native ID.
            var ship = new OwnedTradingShip();
            ship.fleetId = fleet.Id;
            ship.style = fleet.Style;
            ship.init(port, Size.Large, VisitorShipType.Count);
            if (docked)
            {
                ship.mState = State.Landed;
                ship.mStateTime = 0f;
                ship.mObject.transform.position = port.getFloorPosition();
                ship.mObject.transform.rotation = port.getTransform().rotation;
            }
            ship.postInit();
            fleet.NativeShipId = ship.getId();
            fleet.PortId = port.getId();
            return ship;
        }

        internal void BeginDeparture()
        {
            if (ended || mState != State.Landed)
                throw new InvalidOperationException("Only a docked ship can begin departure.");
            departureRequested = true;
        }

        protected override void init(Module targetModule, Size size,
            VisitorShipType visitorShipType = VisitorShipType.Count)
        {
            OwnedLandingNative.Init(this, targetModule, size, visitorShipType);
            SetMerchantField("mName", Fleet == null ? "Owned trading ship" : TradingFleet.Name(Fleet));
            SetMerchantField("mProducts", new ProductAmounts());
            SetMerchantField("mContainedProducts", new ProductAmounts());
            SetMerchantField("mProvidedProducts", new ProductAmounts());
            // Maxwell's cargo adapter sets mNeededProducts and calls startTrading().
            // Do not call onTradeAgreed: it can immediately deliver products.
        }

        protected override GameObject getPrefab()
        {
            ValidateStyle(style);
            return ResourceList.getInstance().Ships.MerchantLarge[style];
        }

        private static void ValidateStyle(int value)
        {
            var models = ResourceList.getInstance().Ships.MerchantLarge;
            if (models == null || value < 0 || value >= models.Length || models[value] == null)
                throw new InvalidOperationException("Saved owned ship style is unavailable: " + value);
        }

        private void SetMerchantField(string name, object value)
        {
            AccessTools.Field(typeof(MerchantShip), name).SetValue(this, value);
        }

        protected override void postInit()
        {
            // MerchantShip.postInit only supplies the normal trader icon after
            // LandingShip builds its model, engine particles, animation and pad targeter.
            base.postInit();
            if (mState == State.Landed || mState == State.ClosingDoor)
            {
                // Native postInit restores the model but does not restore this blocker.
                // This is presentation restoration, never a fleet landing callback.
                OwnedLandingNative.OnLanded(this);
                if (mState == State.ClosingDoor)
                {
                    // Native postInit switches engines off only for Landed and
                    // OpeningDoor, leaving a reloaded closing ship's exhaust on.
                    SetEnginesActive.Invoke(this, new object[] { false });
                    GearDeployed.SetValue(this, true);
                    playAnimation("gear_out", WrapMode.Once);
                    queueAnimation("door_close");
                }
            }
            else if (restoredGear.HasValue
                && (mState == State.Landing || mState == State.TakingOff))
            {
                // Vanilla does not save this flag; without it a ship saved just
                // after liftoff can skip the gear-retraction transition.
                GearDeployed.SetValue(this, restoredGear.Value);
                playAnimation(restoredGear.Value ? "gear_out" : "gear_in", WrapMode.Once);
            }
            if (restoredPresentation != null)
            {
                RestorePresentation(restoredPresentation);
                // Disabling Unity's Animation can discard queued clips. Keep a
                // detached copy for paused saves, not the entire load document.
                restoredPresentation = FeatureSettings.Fleet ? null
                    : new XmlDocument().ImportNode(restoredPresentation, true);
            }
        }

        public override void update(float timeStep)
        {
            if (ended)
                return;
            var port = TargetPort;
            if (port == null || port.isDestroyed())
            {
                portLost = true;
                destroyDeferred();
                return;
            }
            if (!FeatureSettings.Fleet) return;
            // Calling base.update would run MerchantShip's automatic cargo delivery.
            OwnedLandingNative.Update(this, timeStep);
        }

        protected override bool canTakeOff()
        {
            return departureRequested && TradingFleet.Operational(TargetPort)
                && !DisasterManager.getInstance().anyInProgress();
        }

        public override void onLanded()
        {
            OwnedLandingNative.OnLanded(this);
            OwnedShipEvents.Enqueue(fleetId, OwnedShipEvents.Kind.Landed);
        }

        public override void onTakeOff()
        {
            // Skip merchant refunds and NPC trade notifications.
            OwnedLandingNative.OnTakeOff(this);
            Resource.unmarkForTrading(getId());
        }

        public override string getName()
        {
            var fleet = Fleet;
            return fleet == null ? "Owned trading ship" : TradingFleet.Name(fleet);
        }

        public override string getDescription()
        {
            var fleet = Fleet;
            return fleet == null ? "" : TradingFleet.Status(fleet);
        }

        public override void destroy()
        {
            if (ended)
                return;
            bool departed = !portLost && departureRequested && mState == State.TakingOff
                && TargetPort != null && !TargetPort.isDestroyed();
            base.destroy(); // Native blocker/targeter/particles + resource-mark cleanup.
            OwnedShipEvents.Enqueue(fleetId, departed
                ? OwnedShipEvents.Kind.Departed : OwnedShipEvents.Kind.PortLost);
        }

        protected override void end()
        {
            ended = true;
            // Ship.destroyAll calls end(), not destroy(): colony shutdown sends no event.
            base.end();
        }

        protected override void serialize(XmlNode parent, string name)
        {
            base.serialize(parent, name);
            XmlNode node = parent.LastChild;
            Serialization.serializeInt(node, FleetKey, fleetId);
            Serialization.serializeInt(node, StyleKey, style);
            Serialization.serializeBool(node, DepartureKey, departureRequested);
            Serialization.serializeBool(node, GearKey, (bool)GearDeployed.GetValue(this));
            if (restoredPresentation != null)
                node.AppendChild(node.OwnerDocument.ImportNode(restoredPresentation, true));
            else
                SavePresentation(node);
        }

        protected override void deserialize(XmlNode node)
        {
            fleetId = Serialization.deserializeInt(node[FleetKey]);
            var fleet = TradingFleet.Find(fleetId);
            if (fleet == null)
                throw new InvalidOperationException("No fleet record for owned ship " + fleetId);
            style = node[StyleKey] == null ? fleet.Style : Serialization.deserializeInt(node[StyleKey]);
            ValidateStyle(style);
            departureRequested = node[DepartureKey] != null
                && Serialization.deserializeBool(node[DepartureKey]);
            restoredGear = node[GearKey] == null ? (bool?)null
                : Serialization.deserializeBool(node[GearKey]);
            restoredPresentation = node[PresentationKey];
            // Restores native ID, flight and cargo before characters/interactions load.
            base.deserialize(node);
            if (TargetPort == null || !(TargetPort.getModuleType() is ModuleTypeTradingPort))
                throw new InvalidOperationException("Owned ship target is not a Trading Port.");
            fleet.NativeShipId = getId();
            fleet.PortId = TargetPort.getId();
            fleet.Style = style;
        }

        internal static OwnedTradingShip Load(XmlNode node)
        {
            var ship = new OwnedTradingShip();
            ship.deserialize(node);
            ship.postInit();
            if (!FeatureSettings.Fleet)
            {
                // Release only native hauling reservations. The saved order and
                // receipts rebuild demand on the first enabled simulation tick.
                TradingCargo.Cancel(ship.Fleet);
                var animation = ship.mModel.GetComponent<Animation>();
                if (animation != null) animation.enabled = false;
                SetEnginesActive.Invoke(ship, new object[] { false });
            }
            return ship;
        }

        // PlayQueued creates transient AnimationState copies. Keep the returned
        // handles so a door queued behind the landing/gear clip can be persisted.
        internal void ClearQueuedClips() { queuedClips.Clear(); }

        internal void QueueClip(string name)
        {
            var animation = mModel.GetComponent<Animation>();
            if (animation == null) return;
            var names = (List<string>)AccessTools.Field(typeof(LandingShip), "mAnimationNames").GetValue(this);
            foreach (string clip in names)
            {
                if (!clip.Contains(name)) continue;
                if (animation.isPlaying)
                    queuedClips.Add(new QueuedClip { Name = clip, State = animation.PlayQueued(clip) });
                else
                    animation.Play(clip);
            }
        }

        private static XmlElement Element(XmlNode parent, string name)
        {
            var child = parent.OwnerDocument.CreateElement(name);
            parent.AppendChild(child);
            return child;
        }

        private static void Number(XmlElement node, string name, float value)
        {
            node.SetAttribute(name, value.ToString("R", CultureInfo.InvariantCulture));
        }

        private static float Number(XmlElement node, string name)
        {
            float value = Single.Parse(node.GetAttribute(name), CultureInfo.InvariantCulture);
            if (Single.IsNaN(value) || Single.IsInfinity(value))
                throw new FormatException("Non-finite ship animation value: " + name);
            return value;
        }

        private static void SaveTransform(XmlElement node, Transform transform)
        {
            var p = transform.localPosition;
            var q = transform.localRotation;
            var s = transform.localScale;
            Number(node, "px", p.x); Number(node, "py", p.y); Number(node, "pz", p.z);
            Number(node, "qx", q.x); Number(node, "qy", q.y); Number(node, "qz", q.z); Number(node, "qw", q.w);
            Number(node, "sx", s.x); Number(node, "sy", s.y); Number(node, "sz", s.z);
        }

        private static void SavePose(XmlNode parent, Transform prefab, Transform model, string path)
        {
            var node = Element(parent, "part");
            node.SetAttribute("path", path);
            SaveTransform(node, model);
            // Traverse only prefab parts, excluding the generated particle children.
            for (int i = 0; i < prefab.childCount; i++)
                SavePose(parent, prefab.GetChild(i), model.GetChild(i),
                    path.Length == 0 ? i.ToString(CultureInfo.InvariantCulture)
                    : path + "/" + i.ToString(CultureInfo.InvariantCulture));
        }

        private void RestorePose(XmlNode parent)
        {
            foreach (XmlElement node in parent.SelectNodes("part"))
            {
                Transform part = mModel.transform;
                string path = node.GetAttribute("path");
                if (path.Length != 0)
                    foreach (string index in path.Split('/'))
                        part = part.GetChild(Int32.Parse(index, CultureInfo.InvariantCulture));
                part.localPosition = new Vector3(Number(node, "px"), Number(node, "py"), Number(node, "pz"));
                part.localRotation = new Quaternion(Number(node, "qx"), Number(node, "qy"),
                    Number(node, "qz"), Number(node, "qw"));
                part.localScale = new Vector3(Number(node, "sx"), Number(node, "sy"), Number(node, "sz"));
            }
        }

        private string ClipName(Animation animation, AnimationState state)
        {
            var names = (List<string>)AccessTools.Field(typeof(LandingShip), "mAnimationNames").GetValue(this);
            foreach (string name in names)
                if (animation[name].clip == state.clip) return name;
            throw new InvalidOperationException("Unknown native ship animation clip.");
        }

        private static void SaveClip(XmlNode parent, string name, AnimationState state, bool pending)
        {
            var node = Element(parent, "clip");
            node.SetAttribute("name", name);
            node.SetAttribute("pending", pending ? "true" : "false");
            node.SetAttribute("wrap", ((int)state.wrapMode).ToString(CultureInfo.InvariantCulture));
            node.SetAttribute("layer", state.layer.ToString(CultureInfo.InvariantCulture));
            node.SetAttribute("blend", ((int)state.blendMode).ToString(CultureInfo.InvariantCulture));
            Number(node, "time", state.time);
            Number(node, "speed", state.speed);
            Number(node, "weight", state.weight);
        }

        private void SavePresentation(XmlNode parent)
        {
            var root = Element(parent, PresentationKey);
            root.SetAttribute("version", "1");
            SavePose(Element(root, "pose"), getPrefab().transform, mModel.transform, "");
            var animation = mModel.GetComponent<Animation>();
            var clips = Element(root, "clips");
            if (animation == null) return;
            var recorded = new HashSet<AnimationState>();
            foreach (AnimationState state in animation)
                if (state.enabled && recorded.Add(state))
                    SaveClip(clips, ClipName(animation, state), state, false);
            foreach (var queued in queuedClips)
            {
                // Unity invalidates the copied handle once its queued clip ends.
                if (!queued.State || !recorded.Add(queued.State)) continue;
                SaveClip(clips, queued.Name, queued.State, !queued.State.enabled);
            }
        }

        private void RestorePresentation(XmlNode root)
        {
            if (root.Attributes["version"].Value != "1")
                throw new FormatException("Unsupported owned ship presentation version.");
            var animation = mModel.GetComponent<Animation>();
            if (animation != null) animation.Stop(); // Discard postInit's default queue.
            queuedClips.Clear();
            RestorePose(root["pose"]);
            if (animation == null) return;
            // Restore active states first, then enqueue only clips that were
            // actually pending. Never replay onLanded/onTakeOff or reset timers.
            foreach (string pending in new[] { "false", "true" })
                foreach (XmlElement node in root["clips"].SelectNodes("clip[@pending='" + pending + "']"))
                {
                    string name = node.GetAttribute("name");
                    if (animation[name] == null)
                        throw new InvalidOperationException("Saved ship clip is unavailable: " + name);
                    bool queued = pending == "true";
                    var state = queued ? animation.PlayQueued(name) : animation[name];
                    state.wrapMode = (WrapMode)Int32.Parse(node.GetAttribute("wrap"), CultureInfo.InvariantCulture);
                    state.layer = Int32.Parse(node.GetAttribute("layer"), CultureInfo.InvariantCulture);
                    state.blendMode = (AnimationBlendMode)Int32.Parse(node.GetAttribute("blend"), CultureInfo.InvariantCulture);
                    state.time = Number(node, "time");
                    state.speed = Number(node, "speed");
                    state.weight = Number(node, "weight");
                    if (queued) queuedClips.Add(new QueuedClip { Name = name, State = state });
                    else state.enabled = true;
                }
            animation.Sample();
            // Also retain channels left by completed clips and engine orientation,
            // which are not necessarily driven by the currently active clip.
            RestorePose(root["pose"]);
        }
    }

    [HarmonyPatch(typeof(LandingShip), "playAnimation")]
    internal static class OwnedShipAnimationPlay
    {
        private static void Prefix(LandingShip __instance)
        {
            var owned = __instance as OwnedTradingShip;
            if (owned != null) owned.ClearQueuedClips();
        }
    }

    [HarmonyPatch(typeof(LandingShip), "queueAnimation")]
    internal static class OwnedShipAnimationQueue
    {
        private static bool Prefix(LandingShip __instance, string name)
        {
            var owned = __instance as OwnedTradingShip;
            if (owned == null) return true;
            owned.QueueClip(name);
            return false;
        }
    }

    [HarmonyPatch(typeof(LandingShip), "create", new[] { typeof(string), typeof(XmlNode) })]
    internal static class OwnedShipLoadFactory
    {
        private static bool Prefix(string typeName, XmlNode node, ref LandingShip __result)
        {
            if (typeName != typeof(OwnedTradingShip).Name)
                return true;
            __result = OwnedTradingShip.Load(node);
            return false;
        }
    }

    // Carrier targets and Interaction nodes contain the concrete selectable type.
    // Vanilla resolves only Planetbase types in the game assembly here too.
    [HarmonyPatch(typeof(Serialization), "deserializeSelectable")]
    internal static class OwnedShipLoadSelectable
    {
        private static bool Prefix(XmlNode node, ref Selectable __result)
        {
            if (node == null || node.Attributes == null
                || node.Attributes["type-name"] == null
                || node.Attributes["type-name"].Value != typeof(OwnedTradingShip).Name)
                return true;
            int id;
            if (node.Attributes["id"] == null
                || !Int32.TryParse(node.Attributes["id"].Value, out id))
                throw new InvalidOperationException("Invalid owned ship reference.");
            __result = Ship.find(id) as OwnedTradingShip;
            if (__result == null)
                throw new InvalidOperationException("Missing owned ship reference " + id);
            return false;
        }
    }

    [HarmonyPatch(typeof(MerchantShip), "canTrade")]
    internal static class OwnedShipHideNpcTrade
    {
        private static bool Prefix(MerchantShip __instance, ref bool __result)
        {
            if (!(__instance is OwnedTradingShip))
                return true;
            __result = false;
            return false;
        }
    }

    // Native targeters prevent another landing but Construction.isDeleteable
    // only checks whether removing the construction splits the utility grid.
    [HarmonyPatch(typeof(Construction), "isDeleteable")]
    internal static class OwnedShipProtectPort
    {
        internal static bool Occupied(Selectable selected)
        {
            var port = selected as Module;
            return port != null && port.getModuleType() is ModuleTypeTradingPort
                && (port.getTargeterCount() != 0 || TradingFleet.AtPort(port.getId()) != null);
        }

        private static void Postfix(Construction __instance, ref bool buttonEnabled)
        {
            if (Occupied(__instance))
                buttonEnabled = false;
        }
    }

    // Recheck at confirmation: a return flight may reserve a previously empty
    // port after the recycle dialog was opened. Skip refunds and destruction.
    [HarmonyPatch(typeof(Selection), "deleteSelected")]
    internal static class OwnedShipProtectRecycleConfirmation
    {
        private static bool Prefix()
        {
            return !OwnedShipProtectPort.Occupied(Selection.getSelected());
        }
    }

    // Callbacks run after Ship.updateAll has finished iterating and destroying ships.
    // They may change fleet phase, but cannot mutate the native list mid-iteration.
    [HarmonyPatch(typeof(Ship), "updateAll")]
    internal static class OwnedShipEvents
    {
        internal enum Kind { Landed, Departed, PortLost }
        private static readonly Queue<KeyValuePair<int, Kind>> Pending =
            new Queue<KeyValuePair<int, Kind>>();

        internal static void Enqueue(int id, Kind kind)
        {
            Pending.Enqueue(new KeyValuePair<int, Kind>(id, kind));
        }

        internal static void Clear() { Pending.Clear(); }

        private static void Postfix()
        {
            while (Pending.Count != 0)
            {
                var item = Pending.Dequeue();
                var fleet = TradingFleet.Find(item.Key);
                if (fleet == null)
                    continue;
                if (item.Value == Kind.Landed)
                    TradingFleet.OnLanded(fleet);
                else if (item.Value == Kind.Departed)
                    TradingFleet.OnDeparted(fleet);
                else
                    TradingFleet.OnPortLost(fleet);
            }
        }
    }

    [HarmonyPatch(typeof(GameStateGame), "destroy")]
    internal static class OwnedShipEndColony
    {
        private static void Prefix() { OwnedShipEvents.Clear(); }
    }

    // Reflection Invoke would dispatch overrides; reverse patches copy the exact
    // grandparent implementations while retaining their internal virtual hooks.
    [HarmonyPatch]
    internal static class OwnedLandingNative
    {
        [HarmonyReversePatch]
        [HarmonyPatch(typeof(LandingShip), "init")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Init(LandingShip instance, Module targetModule,
            LandingShip.Size size, VisitorShipType visitorShipType)
        {
            throw new NotImplementedException("Harmony reverse patch not installed.");
        }

        [HarmonyReversePatch]
        [HarmonyPatch(typeof(LandingShip), "update")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Update(LandingShip instance, float timeStep)
        {
            throw new NotImplementedException("Harmony reverse patch not installed.");
        }

        [HarmonyReversePatch]
        [HarmonyPatch(typeof(LandingShip), "onLanded")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void OnLanded(LandingShip instance)
        {
            throw new NotImplementedException("Harmony reverse patch not installed.");
        }

        [HarmonyReversePatch]
        [HarmonyPatch(typeof(LandingShip), "onTakeOff")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void OnTakeOff(LandingShip instance)
        {
            throw new NotImplementedException("Harmony reverse patch not installed.");
        }
    }
}
