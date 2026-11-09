#include <atomic>
#include <cstdint>
#include <cstring>
#include <string>
#include <thread>
#include <vector>

#include "native_test.h"
#include "shared_image.h"
#include "shared_rule_header.h"

namespace {

using hostkit_test::SharedImage;
using purplex_hostkit::SharedReadKind;
using purplex_hostkit::SharedReadResult;

std::string document_number(std::uint64_t number) {
    return "document-" + std::to_string(number);
}

// 복사가 끝날 때마다 다음 문서를 공개해 읽는 쪽이 복사 도중 일련번호가 바뀐 상황을 겪게 하는 대역입니다.
class RepublishingCopier : public purplex_hostkit::DocumentCopier {
  public:
    RepublishingCopier(SharedImage& image, int changes) : image_(image), changes_left_(changes) {}

    void copy(std::uint8_t* destination, const std::uint8_t* source, std::size_t length) override {
        std::memcpy(destination, source, length);
        ++copies_;
        if (changes_left_ > 0) {
            --changes_left_;
            const std::uint64_t next = image_.sequence() + 1;
            image_.publish(next, document_number(next));
        }
    }

    int copies() const {
        return copies_;
    }

  private:
    SharedImage& image_;
    int changes_left_;
    int copies_ = 0;
};

struct ChangeCase {
    int changes;
    SharedReadKind expected_kind;
    std::uint64_t expected_sequence;
    int expected_copies;
};

void check_changes_during_copy(const ChangeCase& row) {
    // Given 복사가 끝날 때마다 일련번호가 row.changes번까지 바뀌는 메모리 구간.
    SharedImage image;
    image.publish(1, document_number(1));
    RepublishingCopier copier(image, row.changes);
    // When 마지막 일련번호 0으로 읽는다.
    std::vector<std::uint8_t> buffer;
    const purplex_hostkit::SharedReadRequest request{image.window(), 0, &copier};
    const SharedReadResult result = purplex_hostkit::read_shared_document(request, buffer);
    // Then 결과 종류와 복사 횟수가 기대와 같다.
    check_that(result.kind == row.expected_kind);
    check_that(copier.copies() == row.expected_copies);
    if (row.expected_kind == SharedReadKind::document) {
        check_that(result.sequence == row.expected_sequence);
        check_that(std::string(buffer.begin(), buffer.end()) == document_number(row.expected_sequence));
    }
}

} // namespace

// Scenario: LDAP-001/S-05 복사하는 동안 일련번호가 바뀌면 다시 읽고 3번까지만 한다.
PURPLEX_TEST(one_change_during_the_copy_is_read_again_and_returns_the_newer_document) {
    check_changes_during_copy(ChangeCase{1, SharedReadKind::document, 2, 2});
}

// Scenario: LDAP-001/S-05 복사하는 동안 일련번호가 바뀌면 다시 읽고 3번까지만 한다.
PURPLEX_TEST(two_changes_during_the_copy_still_return_a_document_on_the_third_try) {
    check_changes_during_copy(ChangeCase{2, SharedReadKind::document, 3, 3});
}

// Scenario: LDAP-001/S-05 복사하는 동안 일련번호가 바뀌면 다시 읽고 3번까지만 한다.
PURPLEX_TEST(three_changes_during_the_copy_end_as_next_cycle_without_a_rejection) {
    check_changes_during_copy(ChangeCase{3, SharedReadKind::next_cycle, 0, 3});
}

// Scenario: LDAP-001/S-06 쓰기 스레드와 읽기 스레드가 겹쳐도 찢어진 문서를 돌려주지 않는다.
PURPLEX_TEST(a_reader_overlapping_a_writer_never_returns_a_torn_document) {
    // Given 메모리 배열 하나와 크기가 다른 문서 두 개를 번갈아 쓰는 쓰기 스레드.
    // 홀수 일련번호는 큰 문서, 짝수는 작은 문서입니다.
    const std::string big(200000, 'A');
    const std::string small(17, 'b');
    constexpr std::uint64_t kWrites = 10000;
    SharedImage image;
    image.publish(1, big);
    std::atomic<bool> finished{false};
    std::thread writer([&] {
        for (std::uint64_t sequence = 2; sequence <= kWrites; ++sequence) {
            image.publish(sequence, sequence % 2 == 1 ? big : small);
        }
        finished.store(true, std::memory_order_release);
    });
    // When 읽기 스레드가 쓰기 10,000번이 끝날 때까지 계속 읽는다.
    int rejected = 0;
    int torn = 0;
    std::uint64_t last_sequence = 0;
    std::vector<std::uint8_t> buffer;
    bool more = true;
    while (more) {
        more = !finished.load(std::memory_order_acquire);
        const purplex_hostkit::SharedReadRequest request{image.window(), last_sequence, nullptr};
        const SharedReadResult result = purplex_hostkit::read_shared_document(request, buffer);
        if (result.kind == SharedReadKind::rejected) {
            ++rejected;
        } else if (result.kind == SharedReadKind::document) {
            last_sequence = result.sequence;
            const std::string text(buffer.begin(), buffer.end());
            torn += (text == big || text == small) ? 0 : 1;
        }
    }
    writer.join();
    // Then 돌려받은 문서는 언제나 두 문서 중 하나와 같고 거부 결과는 0번이다.
    check_that(torn == 0);
    check_that(rejected == 0);
    // And 마지막 읽기는 마지막으로 공개된 문서를 돌려준다.
    const purplex_hostkit::SharedReadRequest final_request{image.window(), 0, nullptr};
    const SharedReadResult final_result = purplex_hostkit::read_shared_document(final_request, buffer);
    check_that(final_result.kind == SharedReadKind::document);
    check_that(final_result.sequence == kWrites);
    check_that(std::string(buffer.begin(), buffer.end()) == small);
}
