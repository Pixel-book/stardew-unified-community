#include <stdint.h>
#include "lz4.h"

#if defined(__GNUC__)
#define EXPORT __attribute__((visibility("default")))
#else
#define EXPORT
#endif

/* The game passes null JNI env/class. These wrappers preserve the complete LZ4 ABI. */
EXPORT int Java_org_lwjgl_util_lz4_LZ4_LZ4_1compressBound(void *env, void *clazz, int size)
{
    (void)env; (void)clazz;
    return LZ4_compressBound(size);
}

EXPORT int Java_org_lwjgl_util_lz4_LZ4_nLZ4_1compress_1default(void *env, void *clazz, const char *source, char *destination, int sourceSize, int capacity)
{
    (void)env; (void)clazz;
    return LZ4_compress_default(source, destination, sourceSize, capacity);
}

EXPORT int Java_org_lwjgl_util_lz4_LZ4_nLZ4_1decompress_1safe(void *env, void *clazz, const char *source, char *destination, int compressedSize, int capacity)
{
    (void)env; (void)clazz;
    return LZ4_decompress_safe(source, destination, compressedSize, capacity);
}
