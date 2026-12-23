#include <stdint.h>
#include <time.h>

uint64_t UniclockContinuousNanoseconds(void)
{
    return clock_gettime_nsec_np(CLOCK_MONOTONIC_RAW);
}
