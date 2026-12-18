using System;
using System.Threading.Tasks;
using System.Linq;

namespace RiseOn.Core.Editor {
    /// <summary>Every registration owns its DTO, strict boundary, generated schema and secret-safe plan.</summary>
    public sealed class TypedCoreAction<T> : ITypedCoreAction, IAsyncCoreAction, IAsyncPreviewCoreAction where T : class, new() {
        public ActionDescriptor Descriptor { get; }
        public Type InputType => typeof(T);
        public string GeneratedSchema => ActionInput.Schema<T>();
        readonly ICoreAction implementation;
        readonly Func<T, ActionResult> apply;
        readonly Func<T, string> validate;
        public TypedCoreAction(ActionDescriptor descriptor, Func<T, string> validate, Func<T, ActionResult> apply) {
            Descriptor = descriptor ?? throw new ArgumentNullException(nameof(descriptor));
            Descriptor.inputSchema = GeneratedSchema; this.validate = validate; this.apply = apply;
        }
        internal TypedCoreAction(ICoreAction implementation) {
            this.implementation = implementation ?? throw new ArgumentNullException(nameof(implementation));
            Descriptor = implementation.Descriptor;
            if (Descriptor.asynchronous && implementation is not IAsyncCoreAction) throw new ArgumentException("An asynchronous descriptor requires an asynchronous implementation.");
            Descriptor.inputSchema = GeneratedSchema;
        }
        T Parse(string json) {
            var input = ActionInput.Parse<T>(json);
            ValidateInput(input);
            return input;
        }
        void ValidateInput(T input) {
            var error = validate?.Invoke(input); if (error != null) throw new ArgumentException(error);
        }
        public ActionPlan Preview(string json) {
            T input = null;
            try {
                input = ActionInput.Parse<T>(json);
                ValidateInput(input);
                var plan = implementation?.Preview(json) ?? new ActionPlan { actionId = Descriptor.id, inputJson = json ?? "{}", revision = Revision.Current(), requiresRecompile = Descriptor.requiresRecompile };
                if (ActionInput.HasSecretFields(typeof(T)) || ActionInput.HasSecretValues(input)) { plan.secretToken = SecretInputStore.Put(input); plan.inputJson = ActionInput.MaskSecrets(input); }
                else plan.inputJson = json ?? "{}";
                return plan;
            } catch (Exception) when (ActionInput.HasSecretFields(typeof(T)) || input != null && ActionInput.HasSecretValues(input)) { throw new ArgumentException("Secret input could not be previewed. Its value was redacted."); }
        }
        public async Task<ActionPlan> PreviewAsync(string json) {
            if (implementation is not IAsyncPreviewCoreAction asynchronous) return Preview(json);
            T input = null;
            try {
                input = ActionInput.Parse<T>(json);
                ValidateInput(input);
                var plan = await asynchronous.PreviewAsync(json);
                if (ActionInput.HasSecretFields(typeof(T)) || ActionInput.HasSecretValues(input)) { plan.secretToken = SecretInputStore.Put(input); plan.inputJson = ActionInput.MaskSecrets(input); }
                else plan.inputJson = json ?? "{}";
                return plan;
            } catch (Exception) when (ActionInput.HasSecretFields(typeof(T)) || input != null && ActionInput.HasSecretValues(input)) { throw new ArgumentException("Secret input could not be previewed. Its value was redacted."); }
        }
        ActionPlan Unmask(ActionPlan plan, out T input) {
            var stored = SecretInputStore.Get<T>(plan.secretToken);
            var secret = ActionInput.HasSecretFields(typeof(T)) || stored != null && ActionInput.HasSecretValues(stored);
            input = secret ? stored ?? throw new ArgumentException("Secret preview expired or the Editor reloaded. Preview the secret input again.") : Parse(plan.inputJson);
            // A missing lease cannot authorize inline secrets inside a resolved managed reference.
            if (!secret && ActionInput.HasSecretValues(input)) throw new ArgumentException("Secret input requires a live preview token.");
            return new ActionPlan { actionId = plan.actionId, inputJson = ActionInput.Serialize(input), revision = plan.revision, changes = plan.changes, requiresRecompile = plan.requiresRecompile, warnings = plan.warnings, preparationJson = plan.preparationJson };
        }
        static ActionResult SafeResult(ActionResult result, T input) {
            if (input == null || !ActionInput.HasSecretFields(typeof(T)) && !ActionInput.HasSecretValues(input)) return result;
            var json = Newtonsoft.Json.Linq.JObject.FromObject(result);
            var secrets = ActionInput.SecretStrings(input);
            foreach (var value in json.Descendants().OfType<Newtonsoft.Json.Linq.JValue>().Where(value => value.Type is Newtonsoft.Json.Linq.JTokenType.String))
                foreach (var secret in secrets) value.Value = ((string)value.Value).Replace(secret, "[redacted]");
            return json.ToObject<ActionResult>();
        }
        bool IsCurrent(ActionPlan plan, string revision) => plan != null && plan.actionId == Descriptor.id && !string.IsNullOrEmpty(revision) && plan.revision == revision && revision == Revision.Current();
        public ActionResult Apply(ActionPlan plan, string revision) {
            if (!IsCurrent(plan, revision)) return new() { status = "stalePlan", errorCode = "stalePlan" };
            T input = null;
            try { var raw = Unmask(plan, out input); return SafeResult(implementation == null ? apply(input) : implementation.Apply(raw, revision), input); }
            catch (Exception) when (ActionInput.HasSecretFields(typeof(T)) || !string.IsNullOrEmpty(plan.secretToken) || input != null && ActionInput.HasSecretValues(input)) { return new() { status = "partialFailure", errorCode = "secretActionFailed", message = "The secret action failed. Its input was redacted." }; }
            finally { SecretInputStore.Remove(plan.secretToken); }
        }
        public async Task<ActionResult> ApplyAsync(ActionPlan plan, string revision) {
            if (!Descriptor.asynchronous) return Apply(plan, revision);
            if (!IsCurrent(plan, revision)) return new() { status = "stalePlan", errorCode = "stalePlan" };
            T input = null;
            try {
                var raw = Unmask(plan, out input);
                return SafeResult(await ((IAsyncCoreAction)implementation).ApplyAsync(raw, revision), input);
            } catch (Exception) when (ActionInput.HasSecretFields(typeof(T)) || !string.IsNullOrEmpty(plan.secretToken) || input != null && ActionInput.HasSecretValues(input)) { return new() { status = "partialFailure", errorCode = "secretActionFailed", message = "The secret action failed. Its input was redacted." }; }
            finally { SecretInputStore.Remove(plan.secretToken); }
        }
    }
}