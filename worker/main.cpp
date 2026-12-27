#include <charconv>
#include <cstdint>
#include <iostream>
#include <string_view>
#include <vector>

// Sieve of Eratosthenes: instead of testing every number for divisors,
// cross out the multiples of each prime once. What is left is prime.
std::uint64_t count_primes_below(std::uint64_t limit) {
    std::vector<bool> composite(limit, false);   // 1 bit per number
    std::uint64_t count = 0;
    for (std::uint64_t n = 2; n < limit; ++n) {
        if (composite[n]) continue;
        ++count;
        // Smaller multiples of n were already crossed out by smaller primes.
        for (std::uint64_t m = n * n; m < limit; m += n) composite[m] = true;
    }
    return count;
}

int main(int argc, char** argv) {
    std::uint64_t limit = 0;
    if (argc == 2) {
        const std::string_view text = argv[1];
        const auto [end, error] = std::from_chars(text.data(), text.data() + text.size(), limit);
        if (error != std::errc{} || end != text.data() + text.size()) limit = 0;
    }
    if (limit < 2 || limit > 100'000'000) {
        std::cerr << "usage: prime-count <limit between 2 and 100000000>\n";
        return 1;   // non-zero exit code tells the caller it failed
    }
    std::cout << "{\"count\":" << count_primes_below(limit) << "}\n";
}
