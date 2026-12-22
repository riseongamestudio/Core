using System;

namespace RiseOn.Core {
    /// <summary>The outcome of an SDK call: the pack's own code, and an error when it failed.
    /// Expected outcomes are codes. Exceptions are for programmer mistakes and cancellation.</summary>
    public class Result<TCode> where TCode : struct, Enum {
        public bool IsSuccess => Error == null;
        public TCode Code { get; }
        /// <summary>Null on success and never null on failure.</summary>
        public ResultError Error { get; }

        private protected Result(TCode code, ResultError error) { Code = code; Error = error; }

        public static Result<TCode> Success(TCode code) => new(code, null);
        public static Result<TCode> Failure(TCode code, ResultError error) => new(code, error ?? throw new ArgumentNullException(nameof(error)));

        /// <summary>A complete log line.</summary>
        public override string ToString() => IsSuccess ? Code.ToString() : Code + ": " + Error;
    }

    /// <summary>An outcome that carries a value when the call succeeded.</summary>
    public sealed class Result<T, TCode> : Result<TCode> where TCode : struct, Enum {
        private readonly T value;

        /// <summary>Check <see cref="Result{TCode}.IsSuccess"/> first. Reading the value of a failed call throws.</summary>
        public T Value => IsSuccess ? value : throw new InvalidOperationException("The call has no value. " + this, Error.Exception);

        private Result(T value, TCode code, ResultError error) : base(code, error) { this.value = value; }

        public static Result<T, TCode> Success(T value, TCode code) => new(value, code, null);
        public new static Result<T, TCode> Failure(TCode code, ResultError error) => new(default, code, error ?? throw new ArgumentNullException(nameof(error)));
        public bool TryGetValue(out T result) { result = value; return IsSuccess; }
    }

    /// <summary>Why a call failed, in the pack's words, with the platform's or vendor's own code when there is one.</summary>
    public sealed class ResultError {
        /// <summary>The call that failed, for example "SignInAsync".</summary>
        public string Operation { get; }
        /// <summary>For developers and logs. Player text comes from settings or Localization.</summary>
        public string Message { get; }
        public string VendorDomain { get; }
        public string VendorCode { get; }
        public Exception Exception { get; }

        public ResultError(string operation, string message, string vendorDomain = null, string vendorCode = null, Exception exception = null) {
            if (string.IsNullOrWhiteSpace(operation)) throw new ArgumentException("Name the call that failed.", nameof(operation));
            if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("Say why the call failed.", nameof(message));
            Operation = operation; Message = message; VendorDomain = vendorDomain; VendorCode = vendorCode; Exception = exception;
        }

        public override string ToString() {
            string vendor = VendorDomain == null && VendorCode == null ? "" : " (" + (VendorDomain ?? "vendor") + "/" + (VendorCode ?? "-") + ")";
            // The type name is enough here. Log Exception itself for the stack.
            string cause = Exception == null ? "" : " [" + Exception.GetType().Name + (Message.Contains(Exception.Message) ? "" : ": " + Exception.Message) + "]";
            return Operation + ": " + Message + vendor + cause;
        }
    }
}