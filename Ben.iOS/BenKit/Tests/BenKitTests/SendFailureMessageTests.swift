import Testing
@testable import BenKit

/// What the send screen says when a session didn't go (Ben, 12/06/2026: "Couldn't post that" after
/// switching to another app said nothing about what happened).
@Suite struct SendFailureMessageTests {
    @Test func no_answer_from_the_server_says_the_connection_dropped_and_what_to_do() {
        #expect(FeedActionError.failed(reason: nil).sendMessage
                == "The connection dropped while sending. Tap Send to try again.")
    }

    @Test func the_servers_own_sentence_is_kept() {
        let tooBig = "That session is 1,200 MB; the largest that can be sent is 1,000 MB."
        #expect(FeedActionError.failed(reason: tooBig).sendMessage == tooBig)
    }

    @Test func a_signed_out_phone_is_told_to_sign_in() {
        #expect(FeedActionError.sessionEnded.sendMessage == FeedActionError.sessionEnded.message)
    }
}
