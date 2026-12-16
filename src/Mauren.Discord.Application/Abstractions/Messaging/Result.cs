using System;
using System.Diagnostics.CodeAnalysis;

namespace Mauren.Discord.Application.Abstractions.Messaging
{
    /// <summary>
    /// Represents the outcome of an operation without a return value.
    /// </summary>
    public class Result
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="Result"/> class.
        /// </summary>
        /// <param name="isSuccess">A value indicating whether the operation succeeded.</param>
        /// <param name="error">The error message if the operation failed; otherwise, <see langword="null"/>.</param>
        protected Result(Boolean isSuccess, String? error)
        {
            IsSuccess = isSuccess;
            Error = error;
        }

        /// <summary>
        /// Gets or sets a value indicating whether the operation succeeded.
        /// </summary>
        public Boolean IsSuccess { get; set; }

        /// <summary>
        /// Gets or sets the error message associated with a failed operation.
        /// </summary>
        public String? Error { get; set; }

        /// <summary>
        /// Creates a successful <see cref="Result"/>.
        /// </summary>
        /// <returns>A successful <see cref="Result"/> instance.</returns>
        public static Result Success() => new Result(true, null);

        /// <summary>
        /// Creates a failed <see cref="Result"/> with the specified error message.
        /// </summary>
        /// <param name="error">The error message describing the failure.</param>
        /// <returns>A failed <see cref="Result"/> instance.</returns>
        public static Result Failure(String error) => new Result(false, error);
    }

    /// <summary>
    /// Represents the outcome of an operation that produces a value of type <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The type of the value returned on success.</typeparam>
    public class Result<T> : Result
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="Result{T}"/> class.
        /// </summary>
        /// <param name="value">The value produced by the operation, if successful.</param>
        /// <param name="isSuccess">A value indicating whether the operation succeeded.</param>
        /// <param name="error">The error message if the operation failed; otherwise, <see langword="null"/>.</param>
        protected Result(T? value, Boolean isSuccess, String? error) : base(isSuccess, error)
        {
            Value = value;
        }

        /// <summary>
        /// Gets or sets the value produced by a successful operation.
        /// </summary>
        public T? Value { get; set; }

        /// <summary>
        /// Attempts to retrieve the result value when the operation succeeded.
        /// </summary>
        /// <param name="value">When this method returns, contains the result value if successful; otherwise, the default value.</param>
        /// <returns><see langword="true"/> if the operation succeeded; otherwise, <see langword="false"/>.</returns>
        public Boolean TryGetValue([NotNullWhen(true)] out T? value)
        {
            value = Value;
            return IsSuccess;
        }

        /// <summary>
        /// Creates a successful <see cref="Result{T}"/> containing the specified value.
        /// </summary>
        /// <param name="value">The value produced by the operation.</param>
        /// <returns>A successful <see cref="Result{T}"/> instance.</returns>
        public static Result<T> Success(T value) => new Result<T>(value, true, null);

        /// <summary>
        /// Creates a failed <see cref="Result{T}"/> with the specified error message.
        /// </summary>
        /// <param name="error">The error message describing the failure.</param>
        /// <returns>A failed <see cref="Result{T}"/> instance.</returns>
        public static Result<T> Failure(String error) => new Result<T>(default, false, error);
    }
}
