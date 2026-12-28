#include "primes.hpp"
#include <vector>

// Sieve of Eratosthenes: cross out the multiples of each prime; what is left is prime.
std::uint64_t count_primes_below(std::uint64_t limit) {
    std::vector<bool> composite(limit, false);
    std::uint64_t count = 0;
    for (std::uint64_t n = 2; n < limit; ++n) {
        if (composite[n]) continue;
        ++count;
        for (std::uint64_t m = n * n; m < limit; m += n) composite[m] = true;
    }
    return count;
}
