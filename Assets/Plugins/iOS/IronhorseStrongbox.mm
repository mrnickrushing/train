// Ironhorse's railroad in the player's iCloud key-value store (Game/Platform/Strongbox.cs).
#import <Foundation/Foundation.h>
#include <stdlib.h>
#include <string.h>

static NSUbiquitousKeyValueStore *IHBox(void)
{
    static dispatch_once_t once;
    dispatch_once(&once, ^{ [[NSUbiquitousKeyValueStore defaultStore] synchronize]; });   // pull what iCloud has
    return [NSUbiquitousKeyValueStore defaultStore];
}

extern "C" bool IHBoxReady(void)
{
    return [[NSFileManager defaultManager] ubiquityIdentityToken] != nil;
}

// False if the store refused it (over the 1 MB quota, or iCloud unavailable): the caller says so.
extern "C" bool IHBoxPut(const char *key, const char *value)
{
    if (!key || !value) return false;
    NSString *k = [NSString stringWithUTF8String:key], *v = [NSString stringWithUTF8String:value];
    if ([v lengthOfBytesUsingEncoding:NSUTF8StringEncoding] > 900 * 1024) return false;
    [IHBox() setString:v forKey:k];
    [IHBox() synchronize];
    return [[IHBox() stringForKey:k] isEqualToString:v];
}

// The caller (IL2CPP's marshaller) frees the returned copy.
extern "C" char *IHBoxGet(const char *key)
{
    if (!key) return NULL;
    NSString *value = [IHBox() stringForKey:[NSString stringWithUTF8String:key]];
    return value ? strdup(value.UTF8String) : NULL;
}

extern "C" bool IHBoxDrop(const char *key)
{
    if (!key) return false;
    NSString *k = [NSString stringWithUTF8String:key];
    [IHBox() removeObjectForKey:k];
    [IHBox() synchronize];
    return [IHBox() objectForKey:k] == nil;
}
