using System;
using System.Runtime.ExceptionServices;
using RiseOn.Utility.Editor;

namespace RiseOn.Utility.TestSupport {
    public static class ActionTestUtility {
        public static void Run(Action write) {
            var id = "test.fixture." + Guid.NewGuid().ToString("N"); Exception failure = null;
            ProviderRegistry.Register<EmptyActionInput>(new ActionDescriptor { id = id }, _ => null, _ => {
                try { write(); return new ActionResult { status = "applied", changed = true }; }
                catch (Exception error) { failure = error; return new ActionResult { status = "partialFailure" }; }
            });
            var plan = IssueService.Preview(id, "{}"); var result = IssueService.ApplyPlan(plan, plan.revision);
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            if (result.status != "applied") throw new InvalidOperationException(result.message ?? result.status);
        }
    }
}