using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Kyrodan.HiDrive.Requests
{
    // Download body read by the caller after SendAsync returned: the client timeout keeps running and aborts it.
    // A read aborted that way throws TimeoutException instead of ObjectDisposedException/IOException.
    // Disposing the stream also releases the timer and the link to the caller's CancellationToken.
    internal sealed class TimeoutStream : Stream
    {
        private readonly Stream _inner;
        private readonly CancellationTokenSource _cts;
        private readonly CancellationToken _callerToken;
        private readonly CancellationTokenRegistration _registration;

        public TimeoutStream(Stream inner, CancellationTokenSource cts, CancellationToken callerToken)
        {
            _inner = inner;
            _cts = cts;
            _callerToken = callerToken;
            _registration = cts.Token.Register(inner.Dispose);
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            try
            {
                return _inner.Read(buffer, offset, count);
            }
            catch (Exception e) when (IsTimeout(e))
            {
                throw CreateTimeoutException(e);
            }
        }

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            try
            {
                return await _inner.ReadAsync(buffer, offset, count, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e) when (IsTimeout(e))
            {
                throw CreateTimeoutException(e);
            }
        }

        private bool IsTimeout(Exception e)
        {
            return _cts.IsCancellationRequested && !_callerToken.IsCancellationRequested
                   && (e is ObjectDisposedException || e is IOException || e is OperationCanceledException);
        }

        private static TimeoutException CreateTimeoutException(Exception inner)
        {
            return new TimeoutException("The download did not finish within HiDriveClient.Timeout.", inner);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _registration.Dispose();
                _inner.Dispose();
                _cts.Dispose();
            }

            base.Dispose(disposing);
        }

        public override bool CanRead { get { return _inner.CanRead; } }
        public override bool CanSeek { get { return false; } }
        public override bool CanWrite { get { return false; } }
        public override long Length { get { throw new NotSupportedException(); } }
        public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
        public override void SetLength(long value) { throw new NotSupportedException(); }
        public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
    }
}
