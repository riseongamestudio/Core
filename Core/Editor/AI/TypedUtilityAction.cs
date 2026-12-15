using System;
using System.Threading.Tasks;
using System.Linq;

namespace RiseOn.Utility.Editor {
    /// <summary>Every registration owns its DTO, strict boundary, generated schema and secret-safe plan.</summary>
    public sealed class TypedUtilityAction<T> : ITypedUtilityAction, IAsyncUtilityAction where T : class, new() {
        public ActionDescriptor Descriptor { get; }
        public Type InputType => typeof(T);
        public string GeneratedSchema => ActionInput.Schema<T>();
        readonly IUtilityAction implementation;
        readonly Func<T, ActionResult> apply;
        readonly Func<T, string> validate;
        public TypedUtilityAction(ActionDescriptor descriptor, Func<T, string> validate, Func<T, ActionResult> apply) {
            Descriptor = descriptor ?? throw new ArgumentNullException(nameof(descriptor));
            Descriptor.inputSchema = GeneratedSchema; this.validate = validate; this.apply = apply;
        }
        internal TypedUtilityAction(IUtilityAction implementation) {
            this.implementation = implementation ?? throw new ArgumentNullException(nameof(implementation));
            Descriptor = implementation.Descriptor;
            if (Descriptor.asynchronous && implementation is not IAsyncUtilityAction) throw new ArgumentException("An asynchronous descriptor requires an asynchronous implementation.");
            Descriptor.inputSchema = GeneratedSchema;
        }
        T Parse(string json) {
            var input = ActionInput.Parse<T>(json);
            var error = validate?.Invoke(input); if (error != null) throw new ArgumentException(error);
            return input;
        }
        public ActionPlan Preview(string json) {
            try {
                var input = Parse(json);
                var plan = implementation?.Preview(json) ?? new ActionPlan { actionId = Descriptor.id, inputJson = json ?? "{}", revision = Revision.Current(), requiresRecompile = Descriptor.requiresRecompile };
                if (ActionInput.HasSecretFields(typeof(T))) { plan.secretToken = SecretInputStore.Put(input); plan.inputJson = ActionInput.MaskSecrets(input); }
                else plan.inputJson = json ?? "{}";
                return plan;
            } catch (Exception) when (ActionInput.HasSecretFields(typeof(T))) { throw new ArgumentException("Secret input could not be previewed. Its value was redacted."); }
        }
        ActionPlan Unmask(ActionPlan plan, out T input) {
            input = !ActionInput.HasSecretFields(typeof(T)) ? Parse(plan.inputJson) : SecretInputStore.Get<T>(plan.secretToken) ?? throw new ArgumentException("Secret preview expired or the Editor reloaded. Preview the secret input again.");
            return new ActionPlan { actionId = plan.actionId, inputJson = ActionInput.Serialize(input), revision = plan.revision, changes = plan.changes, requiresRecompile = plan.requiresRecompile, warnings = plan.warnings };
        }
        static ActionResult SafeResult(ActionResult result, T input) {
            if (input == null || !ActionInput.HasSecretFields(typeof(T))) return result;
            var json = Newtonsoft.Json.Linq.JObject.FromObject(result);
            var secrets = ActionInput.Fields(typeof(T)).Where(field => field.IsDefined(typeof(SecretAttribute), true)).Select(field => field.GetValue(input)?.ToString()).Where(value => !string.IsNullOrEmpty(value)).ToArray();
            foreach (var value in json.Descendants().OfType<Newtonsoft.Json.Linq.JValue>().Where(value => value.Type is Newtonsoft.Json.Linq.JTokenType.String))
                foreach (var secret in secrets) value.Value = ((string)value.Value).Replace(secret, "[redacted]");
            return json.ToObject<ActionResult>();
        }
        bool IsCurrent(ActionPlan plan, string revision) => plan != null && plan.actionId == Descriptor.id && !string.IsNullOrEmpty(revision) && plan.revision == revision && revision == Revision.Current();
        public ActionResult Apply(ActionPlan plan, string revision) {
            if (!IsCurrent(plan, revision)) return new() { status = "stalePlan", errorCode = "stalePlan" };
            try { var raw = Unmask(plan, out var input); return SafeResult(implementation == null ? apply(input) : implementation.Apply(raw, revision), input); }
            catch (Exception) when (ActionInput.HasSecretFields(typeof(T))) { return new() { status = "partialFailure", errorCode = "secretActionFailed", message = "The secret action failed. Its input was redacted." }; }
            finally { SecretInputStore.Remove(plan.secretToken); }
        }
        public async Task<ActionResult> ApplyAsync(ActionPlan plan, string revision) {
            if (!Descriptor.asynchronous) return Apply(plan, revision);
            if (!IsCurrent(plan, revision)) return new() { status = "stalePlan", errorCode = "stalePlan" };
            try {
                var raw = Unmask(plan, out var input);
                return SafeResult(await ((IAsyncUtilityAction)implementation).ApplyAsync(raw, revision), input);
            } catch (Exception) when (ActionInput.HasSecretFields(typeof(T))) { return new() { status = "partialFailure", errorCode = "secretActionFailed", message = "The secret action failed. Its input was redacted." }; }
            finally { SecretInputStore.Remove(plan.secretToken); }
        }
    }
}