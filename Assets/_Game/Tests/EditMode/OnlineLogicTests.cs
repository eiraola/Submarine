using System;
using NUnit.Framework;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using Unity.Services.Relay;

namespace Submarine.Online.Tests
{
    public sealed class PlayerNameTests
    {
        [TestCase("Ana", "Ana")]
        [TestCase("  Ana  ", "Ana")]
        [TestCase("A\nna\t", "Ana")]
        [TestCase("Íñigo Ñ", "Íñigo Ñ")]
        [TestCase("1234567890123456", "1234567890123456")]
        public void AcceptsAndCleansValidNames(string raw, string expected)
        {
            Assert.IsTrue(PlayerName.TryClean(raw, out var clean));
            Assert.AreEqual(expected, clean);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("\n\t")]
        [TestCase("\u200B\u200B")]
        [TestCase("12345678901234567")]
        public void RejectsInvalidNames(string raw)
        {
            Assert.IsFalse(PlayerName.TryClean(raw, out _));
        }

        [Test]
        public void CountsEmojisAsTwoCharacters()
        {
            var fish = "\U0001F41F";
            Assert.IsTrue(PlayerName.TryClean("12345678901234" + fish, out _));
            Assert.IsFalse(PlayerName.TryClean("123456789012345" + fish, out _));
        }

        [Test]
        public void PayloadKeepsTheName()
        {
            Assert.IsTrue(PlayerName.TryReadPayload(PlayerName.ToPayload("Íñigo"), out var clean));
            Assert.AreEqual("Íñigo", clean);
        }

        [Test]
        public void RejectsBrokenPayloads()
        {
            Assert.IsFalse(PlayerName.TryReadPayload(null, out _));
            Assert.IsFalse(PlayerName.TryReadPayload(new byte[0], out _));
            Assert.IsFalse(PlayerName.TryReadPayload(new byte[200], out _));
        }
    }

    public sealed class PlayerIdentityTests
    {
        [Test]
        public void PayloadKeepsIdAndName()
        {
            Assert.IsTrue(PlayerIdentity.TryReadPayload(PlayerIdentity.ToPayload("local-1", "Íñigo"), out var identity));
            Assert.AreEqual("local-1", identity.Id);
            Assert.AreEqual("Íñigo", identity.Name);
        }

        [TestCase("", "Ana")]
        [TestCase("local-1", "")]
        [TestCase("local-1", "12345678901234567")]
        public void RejectsIncompletePayloads(string id, string name)
        {
            Assert.IsFalse(PlayerIdentity.TryReadPayload(PlayerIdentity.ToPayload(id, name), out _));
        }

        [Test]
        public void RejectsBrokenPayloads()
        {
            Assert.IsFalse(PlayerIdentity.TryReadPayload(null, out _));
            Assert.IsFalse(PlayerIdentity.TryReadPayload(new byte[0], out _));
            Assert.IsFalse(PlayerIdentity.TryReadPayload(new byte[200], out _));
            Assert.IsFalse(PlayerIdentity.TryReadPayload(PlayerName.ToPayload("Ana"), out _));
        }
    }

    public sealed class OnlineErrorMapperTests
    {
        [TestCase(SessionError.SessionNotFound, "", OnlineError.SessionNotFound)]
        [TestCase(SessionError.SessionDeleted, "", OnlineError.SessionNotFound)]
        [TestCase(SessionError.SessionConflict, "", OnlineError.PreviousConnectionOpen)]
        [TestCase(SessionError.RateLimitExceeded, "", OnlineError.TooManyRequests)]
        [TestCase(SessionError.NetworkSetupFailed, "", OnlineError.ConnectionFailed)]
        [TestCase(SessionError.Unknown, "session is full", OnlineError.SessionFull)]
        [TestCase(SessionError.Unknown, "invalid join code", OnlineError.SessionNotFound)]
        [TestCase(SessionError.Unknown, "HTTP 0: (0) Cannot resolve destination host", OnlineError.ServicesUnavailable)]
        [TestCase(SessionError.SessionTypeAlreadyExists, "", OnlineError.PreviousConnectionOpen)]
        [TestCase(SessionError.Unknown, "algo distinto", OnlineError.Unknown)]
        public void MapsSessionErrors(SessionError error, string message, OnlineError expected)
        {
            var exception = new SessionException(message, error, null);
            Assert.AreEqual(expected, OnlineErrorMapper.FromException(exception, string.Empty));
        }

        [TestCase(OnlineErrorMapper.FullReason, OnlineError.SessionFull)]
        [TestCase(OnlineErrorMapper.AlreadyConnectedReason, OnlineError.PreviousConnectionOpen)]
        [TestCase("Disconnected due to host shutting down.", OnlineError.HostLeft)]
        [TestCase("Client-2 disconnected by server.", OnlineError.VersionMismatch)]
        [TestCase(OnlineErrorMapper.DifferentMapReason, OnlineError.VersionMismatch)]
        public void HostReasonWinsOverTheException(string reason, OnlineError expected)
        {
            var exception = new SessionException("fallo", SessionError.NetworkSetupFailed, null);
            Assert.AreEqual(expected, OnlineErrorMapper.FromException(exception, reason));
        }

        [TestCase(RelayExceptionReason.NetworkError, OnlineError.ServicesUnavailable)]
        [TestCase(RelayExceptionReason.RateLimited, OnlineError.TooManyRequests)]
        [TestCase(RelayExceptionReason.JoinCodeNotFound, OnlineError.ConnectionFailed)]
        public void MapsRelayErrors(RelayExceptionReason reason, OnlineError expected)
        {
            var exception = new SessionException("Failed to join allocation", SessionError.Unknown,
                new RelayServiceException(reason, "relay"));
            Assert.AreEqual(expected, OnlineErrorMapper.FromException(exception, null));
        }

        [TestCase("Connection closed due to timed out.")]
        [TestCase("Connection closed due to maximum connection attempts reached.")]
        public void TimeoutIsNotAVersionMismatch(string reason)
        {
            var exception = new SessionException("fallo", SessionError.NetworkSetupFailed, null);
            Assert.AreEqual(OnlineError.ConnectionFailed, OnlineErrorMapper.FromException(exception, reason));
        }

        [Test]
        public void MapsServiceFailures()
        {
            Assert.AreEqual(OnlineError.ServicesUnavailable, OnlineErrorMapper.FromException(
                new RequestFailedException(CommonErrorCodes.TransportError, "sin red"), null));
            Assert.AreEqual(OnlineError.TooManyRequests, OnlineErrorMapper.FromException(
                new RequestFailedException(CommonErrorCodes.TooManyRequests, "demasiadas"), null));
            Assert.AreEqual(OnlineError.Unknown, OnlineErrorMapper.FromException(new InvalidOperationException(), null));
        }

        [Test]
        public void DistinguishesHostLeavingFromLostConnection()
        {
            Assert.AreEqual(OnlineError.HostLeft, OnlineErrorMapper.FromDisconnection(
                "Disconnected due to host shutting down."));
            Assert.AreEqual(OnlineError.ConnectionLost, OnlineErrorMapper.FromDisconnection("timed out"));
            Assert.AreEqual(OnlineError.ConnectionLost, OnlineErrorMapper.FromDisconnection(null));
            Assert.AreEqual(OnlineError.VersionMismatch, OnlineErrorMapper.FromDisconnection(OnlineErrorMapper.DifferentMapReason));
        }
    }
}
