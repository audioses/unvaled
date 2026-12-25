using System.Reflection;
using HarmonyLib;

namespace Unvaled.Infra
{
    /// <summary>
    /// A config-toggled unit with its own Harmony instance, the GameAccess members it needs, and a tick
    /// (ARCHITECTURE §2). FeatureHost decides whether it goes live.
    /// </summary>
    internal abstract class Feature
    {
        private static readonly string[] None = new string[0];

        /// <summary>"saveguard", "gauntlet", "cutsceneskip", "devtools".</summary>
        public abstract string Id { get; }

        /// <summary>Ids of features that must be live first.</summary>
        public virtual string[] Requires => None;

        /// <summary>GameAccess keys; any of them missing keeps the feature off.</summary>
        public virtual string[] RequiredMembers => None;

        public bool Live { get; internal set; }

        protected Harmony H { get; private set; }

        internal void Attach(Harmony h) => H = h;

        /// <summary>Apply every patch to <paramref name="h"/>. Throwing here leaves the feature off.</summary>
        protected internal abstract void Patch(Harmony h);

        /// <summary>Every method Patch touches; the host checks each one really carries this feature's patch.</summary>
        protected internal abstract MethodBase[] PatchedTargets { get; }

        public virtual void Tick(float dt) { }

        /// <summary>Plugin OnDestroy: dispose InputActions, undo every event subscription.</summary>
        public virtual void Shutdown() { }
    }
}
