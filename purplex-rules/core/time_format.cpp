#include "time_format.h"

#include <cstdio>

#include "document_limits.h"

namespace purplex_rules {

namespace {

constexpr std::int64_t kSecondsPerDay = 86400;

struct CivilDate {
    std::int64_t year;
    int month;
    int day;
};

bool is_leap(std::int64_t year) {
    return (year % 4 == 0 && year % 100 != 0) || year % 400 == 0;
}

int days_in_month(std::int64_t year, int month) {
    static constexpr int kDays[] = {31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31};
    return month == 2 && is_leap(year) ? 29 : kDays[month - 1];
}

// 그레고리력 날짜의 1970-01-01 이후 일수(H. Hinnant의 civil calendar 알고리즘).
std::int64_t days_from_civil(const CivilDate& date) {
    const std::int64_t year = date.month <= 2 ? date.year - 1 : date.year;
    const std::int64_t era = (year >= 0 ? year : year - 399) / 400;
    const std::int64_t year_of_era = year - era * 400;
    const std::int64_t month_index = date.month > 2 ? date.month - 3 : date.month + 9;
    const std::int64_t day_of_year = (153 * month_index + 2) / 5 + date.day - 1;
    const std::int64_t day_of_era = year_of_era * 365 + year_of_era / 4 - year_of_era / 100 + day_of_year;
    return era * 146097 + day_of_era - 719468;
}

CivilDate civil_from_days(std::int64_t days) {
    days += 719468;
    const std::int64_t era = (days >= 0 ? days : days - 146096) / 146097;
    const std::int64_t day_of_era = days - era * 146097;
    const std::int64_t year_of_era =
            (day_of_era - day_of_era / 1460 + day_of_era / 36524 - day_of_era / 146096) / 365;
    const std::int64_t day_of_year = day_of_era - (365 * year_of_era + year_of_era / 4 - year_of_era / 100);
    const std::int64_t month_index = (5 * day_of_year + 2) / 153;
    const int day = static_cast<int>(day_of_year - (153 * month_index + 2) / 5 + 1);
    const int month = static_cast<int>(month_index < 10 ? month_index + 3 : month_index - 9);
    const std::int64_t year = year_of_era + era * 400 + (month <= 2 ? 1 : 0);
    return CivilDate{year, month, day};
}

// 고정 너비 십진 필드의 값. 중간에 잘렸거나 숫자가 아닌 문자가 있으면 -1.
int field_value(std::string_view digits, std::size_t width) {
    if (digits.size() < width) {
        return -1;
    }
    int value = 0;
    for (std::size_t index = 0; index < width; ++index) {
        if (digits[index] < '0' || digits[index] > '9') {
            return -1;
        }
        value = value * 10 + (digits[index] - '0');
    }
    return value;
}

bool has_separators(std::string_view text) {
    return text.size() >= 19 && text[4] == '-' && text[7] == '-' && text[10] == 'T' && text[13] == ':' &&
           text[16] == ':';
}

// 초 뒤의 오프셋 부분: "Z" 또는 "+HH:MM"/"-HH:MM"이며 앞에 1 ~ 9자리 소수부가 올 수 있다.
std::optional<std::int64_t> zone_seconds(std::string_view rest) {
    if (!rest.empty() && rest[0] == '.') {
        std::size_t digits = 1;
        while (digits < rest.size() && rest[digits] >= '0' && rest[digits] <= '9') {
            ++digits;
        }
        if (digits == 1 || digits > 10) {
            return std::nullopt;
        }
        rest = rest.substr(digits);
    }
    if (rest == "Z") {
        return 0;
    }
    if (rest.size() != 6 || (rest[0] != '+' && rest[0] != '-') || rest[3] != ':') {
        return std::nullopt;
    }
    const int hours = field_value(rest.substr(1), 2);
    const int minutes = field_value(rest.substr(4), 2);
    if (hours < 0 || minutes < 0 || hours > 23 || minutes > 59) {
        return std::nullopt;
    }
    const std::int64_t offset = hours * 3600LL + minutes * 60LL;
    return rest[0] == '+' ? offset : -offset;
}

} // namespace

std::optional<std::int64_t> read_rfc3339_seconds(std::string_view text) {
    if (!has_separators(text)) {
        return std::nullopt;
    }
    const int year = field_value(text, 4);
    const int month = field_value(text.substr(5), 2);
    const int day = field_value(text.substr(8), 2);
    const int hour = field_value(text.substr(11), 2);
    const int minute = field_value(text.substr(14), 2);
    const int second = field_value(text.substr(17), 2);
    const bool digits = year >= 0 && day >= 0 && hour >= 0 && minute >= 0 && second >= 0;
    if (!digits || month < 1 || month > 12 || day < 1 || day > days_in_month(year, month) || hour > 23 ||
        minute > 59 || second > 59) {
        return std::nullopt;
    }
    const std::optional<std::int64_t> offset = zone_seconds(text.substr(19));
    if (!offset) {
        return std::nullopt;
    }
    const std::int64_t local = days_from_civil(CivilDate{year, month, day}) * kSecondsPerDay + hour * 3600LL +
                               minute * 60LL + second;
    const std::int64_t utc = local - *offset;
    if (utc < kEarliestUnixSeconds || utc > kLatestUnixSeconds) {
        return std::nullopt;
    }
    return utc;
}

std::string utc_text(std::int64_t seconds) {
    const std::int64_t days = (seconds >= 0 ? seconds : seconds - (kSecondsPerDay - 1)) / kSecondsPerDay;
    const std::int64_t of_day = seconds - days * kSecondsPerDay;
    const CivilDate date = civil_from_days(days);
    char text[32] = {};
    std::snprintf(
            text,
            sizeof(text),
            "%04lld-%02d-%02dT%02lld:%02lld:%02lldZ",
            static_cast<long long>(date.year),
            date.month,
            date.day,
            static_cast<long long>(of_day / 3600),
            static_cast<long long>((of_day / 60) % 60),
            static_cast<long long>(of_day % 60)
    );
    return text;
}

} // namespace purplex_rules
