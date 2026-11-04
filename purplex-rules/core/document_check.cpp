#include "document_check.h"

namespace purplex_rules {

namespace {

std::string oversize_error(std::size_t length) {
    return "offset " + std::to_string(kMaxDocumentBytes) + ": 문서 크기가 상한 " +
           std::to_string(kMaxDocumentBytes) + "바이트를 넘었습니다 (" + std::to_string(length) + "바이트)";
}

} // namespace

DocumentVerdict check_document(std::span<const std::uint8_t> document) {
    DocumentVerdict verdict;
    if (document.empty()) {
        verdict.errors.emplace_back("offset 0: 문서가 비어 있습니다");
    } else if (document.size() > kMaxDocumentBytes) {
        verdict.errors.push_back(oversize_error(document.size()));
    }
    verdict.accepted = verdict.errors.empty();
    return verdict;
}

} // namespace purplex_rules
