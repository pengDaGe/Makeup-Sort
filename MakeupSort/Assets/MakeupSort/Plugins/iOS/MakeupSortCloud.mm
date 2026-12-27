#import <Foundation/Foundation.h>

// 都只在主线程调用。返回给 C# 的字符串用 strdup 分配，由 IL2CPP 释放。

static BOOL cloudChanged = NO;

static char *CopyString(NSString *text)
{
    return strdup(text.UTF8String ?: "");
}

extern "C" void MakeupSortCloudStart(void)
{
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        NSUbiquitousKeyValueStore *store = NSUbiquitousKeyValueStore.defaultStore;
        [NSNotificationCenter.defaultCenter addObserverForName:NSUbiquitousKeyValueStoreDidChangeExternallyNotification
                                                        object:store
                                                         queue:NSOperationQueue.mainQueue
                                                    usingBlock:^(NSNotification *notification) {
            NSNumber *reason = notification.userInfo[NSUbiquitousKeyValueStoreChangeReasonKey];
            NSLog(@"[MakeupSort] iCloud changed, reason %@", reason);
            // 超出配额时没有新数据，只留日志。
            if (reason.integerValue != NSUbiquitousKeyValueStoreQuotaViolationChange)
            {
                cloudChanged = YES;
            }
        }];
        [store synchronize];
    });
}

extern "C" char *MakeupSortCloudRead(const char *prefix)
{
    NSString *wanted = @(prefix);
    NSMutableDictionary<NSString *, NSString *> *result = [NSMutableDictionary dictionary];
    [NSUbiquitousKeyValueStore.defaultStore.dictionaryRepresentation enumerateKeysAndObjectsUsingBlock:^(NSString *key, id value, BOOL *stop) {
        if ([key hasPrefix:wanted] && [value isKindOfClass:NSString.class])
        {
            result[key] = value;
        }
    }];
    NSData *json = [NSJSONSerialization dataWithJSONObject:result options:0 error:nil];
    return CopyString([[NSString alloc] initWithData:json encoding:NSUTF8StringEncoding]);
}

extern "C" void MakeupSortCloudWrite(const char *key, const char *value)
{
    NSUbiquitousKeyValueStore *store = NSUbiquitousKeyValueStore.defaultStore;
    [store setString:@(value) forKey:@(key)];
    [store synchronize];
}

extern "C" int MakeupSortCloudTakeChanged(void)
{
    BOOL changed = cloudChanged;
    cloudChanged = NO;
    return changed ? 1 : 0;
}

// 在 iPhone「设置」里为本应用单独选了语言时，第一项就是那种语言。
extern "C" char *MakeupSortPreferredLanguage(void)
{
    return CopyString(NSLocale.preferredLanguages.firstObject);
}
