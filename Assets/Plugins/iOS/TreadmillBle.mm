// CoreBluetooth bridge for the treadmill app.
//
// Finds one Bluetooth Fitness Machine (FTMS, service 0x1826), connects,
// subscribes to Treadmill Data (2ACD), Machine Status (2ADA) and the Control
// Point (2AD9), and reads the supported ranges (2AD4, 2AD5). Everything is
// reported to Unity as strings through UnitySendMessage:
//   OnBleState: "scanning" | "connecting|<name>" | "ready|<name>" |
//               "disconnected|<reason>" | "unauthorized|<reason>" | "unavailable|<reason>"
//   OnBleData:  "<4 hex digit characteristic>|<hex bytes>"

#import <Foundation/Foundation.h>
#import <CoreBluetooth/CoreBluetooth.h>

extern "C" void UnitySendMessage(const char* obj, const char* method, const char* msg);

@interface TMBle : NSObject <CBCentralManagerDelegate, CBPeripheralDelegate>
@property(nonatomic, strong) CBCentralManager* central;
@property(nonatomic, strong) CBPeripheral* peripheral;
@property(nonatomic, strong) CBCharacteristic* controlPoint;
@property(nonatomic, copy) NSString* receiver;
@property(nonatomic, copy) NSString* nameHint;
@property(nonatomic, assign) BOOL wantConnection;
@property(nonatomic, assign) BOOL readySent;
@end

@implementation TMBle

+ (TMBle*)shared
{
    static TMBle* instance = nil;
    static dispatch_once_t once;
    dispatch_once(&once, ^{ instance = [[TMBle alloc] init]; });
    return instance;
}

+ (CBUUID*)ftms { return [CBUUID UUIDWithString:@"1826"]; }

- (void)send:(NSString*)method message:(NSString*)message
{
    if (self.receiver.length == 0) return;
    UnitySendMessage(self.receiver.UTF8String, method.UTF8String, message.UTF8String);
}

- (void)state:(NSString*)message { [self send:@"OnBleState" message:message]; }

- (NSString*)deviceName
{
    return self.peripheral.name.length > 0 ? self.peripheral.name : @"Treadmill";
}

- (void)ensureCentral
{
    // Creating the manager is what triggers the iOS Bluetooth permission prompt.
    if (self.central == nil)
    {
        self.central = [[CBCentralManager alloc] initWithDelegate:self queue:dispatch_get_main_queue()];
    }
}

- (void)connect
{
    self.wantConnection = YES;
    [self ensureCentral];
    [self startIfPossible];
}

- (void)startIfPossible
{
    if (!self.wantConnection || self.central == nil) return;
    switch (self.central.state)
    {
        case CBManagerStatePoweredOn:
            break;
        case CBManagerStateUnauthorized:
            [self state:@"unauthorized|Allow Bluetooth for this app in Settings"];
            return;
        case CBManagerStatePoweredOff:
            [self state:@"unavailable|Bluetooth is turned off"];
            return;
        case CBManagerStateUnsupported:
            [self state:@"unavailable|This device has no Bluetooth LE"];
            return;
        default:
            return; // unknown or resetting: wait for centralManagerDidUpdateState
    }

    if (self.peripheral != nil)
    {
        if (self.peripheral.state == CBPeripheralStateConnected || self.peripheral.state == CBPeripheralStateConnecting) return;
        [self state:[NSString stringWithFormat:@"connecting|%@", [self deviceName]]];
        [self.central connectPeripheral:self.peripheral options:nil];
        return;
    }

    // A treadmill already connected to iOS (for example by another app) does not advertise.
    NSArray<CBPeripheral*>* known = [self.central retrieveConnectedPeripheralsWithServices:@[[TMBle ftms]]];
    if (known.count > 0)
    {
        [self adopt:known.firstObject];
        return;
    }

    [self state:@"scanning"];
    // No service filter: some consoles put FTMS only in service data, so match by hand in didDiscover.
    [self.central scanForPeripheralsWithServices:nil options:nil];
}

- (void)adopt:(CBPeripheral*)p
{
    [self.central stopScan];
    self.peripheral = p;
    p.delegate = self;
    self.readySent = NO;
    self.controlPoint = nil;
    [self state:[NSString stringWithFormat:@"connecting|%@", [self deviceName]]];
    [self.central connectPeripheral:p options:nil];
}

- (void)disconnect
{
    self.wantConnection = NO;
    [self.central stopScan];
    if (self.peripheral != nil) [self.central cancelPeripheralConnection:self.peripheral];
    self.peripheral = nil;
    self.controlPoint = nil;
    [self state:@"disconnected|closed"];
}

- (void)writeControlPoint:(NSData*)data
{
    if (self.peripheral == nil || self.controlPoint == nil) return;
    [self.peripheral writeValue:data forCharacteristic:self.controlPoint type:CBCharacteristicWriteWithResponse];
}

#pragma mark CBCentralManagerDelegate

- (void)centralManagerDidUpdateState:(CBCentralManager*)central
{
    [self startIfPossible];
}

- (void)centralManager:(CBCentralManager*)central
 didDiscoverPeripheral:(CBPeripheral*)peripheral
     advertisementData:(NSDictionary<NSString*, id>*)ad
                  RSSI:(NSNumber*)RSSI
{
    if (self.peripheral != nil) return;
    BOOL match = NO;
    NSArray* services = ad[CBAdvertisementDataServiceUUIDsKey];
    if ([services containsObject:[TMBle ftms]]) match = YES;
    NSDictionary* serviceData = ad[CBAdvertisementDataServiceDataKey];
    if (serviceData[[TMBle ftms]] != nil) match = YES;
    NSString* name = ad[CBAdvertisementDataLocalNameKey] ?: peripheral.name;
    if (!match && self.nameHint.length > 0 && name != nil &&
        [name rangeOfString:self.nameHint options:NSCaseInsensitiveSearch].location != NSNotFound) match = YES;
    if (match) [self adopt:peripheral];
}

- (void)centralManager:(CBCentralManager*)central didConnectPeripheral:(CBPeripheral*)peripheral
{
    [peripheral discoverServices:@[[TMBle ftms]]];
}

- (void)centralManager:(CBCentralManager*)central didFailToConnectPeripheral:(CBPeripheral*)peripheral error:(NSError*)error
{
    [self state:[NSString stringWithFormat:@"disconnected|%@", error.localizedDescription ?: @"could not connect"]];
    if (self.wantConnection) [self.central connectPeripheral:peripheral options:nil];
}

- (void)centralManager:(CBCentralManager*)central didDisconnectPeripheral:(CBPeripheral*)peripheral error:(NSError*)error
{
    if (peripheral != self.peripheral) return;
    self.controlPoint = nil;
    self.readySent = NO;
    [self state:[NSString stringWithFormat:@"disconnected|%@", error.localizedDescription ?: @"link closed"]];
    // A pending connect has no timeout: iOS reconnects as soon as the treadmill is back in range.
    if (self.wantConnection) [self.central connectPeripheral:peripheral options:nil];
}

#pragma mark CBPeripheralDelegate

- (void)peripheral:(CBPeripheral*)peripheral didDiscoverServices:(NSError*)error
{
    BOOL found = NO;
    for (CBService* s in peripheral.services)
    {
        if ([s.UUID isEqual:[TMBle ftms]])
        {
            found = YES;
            [peripheral discoverCharacteristics:nil forService:s];
        }
    }
    if (!found) [self state:@"unavailable|This device has no Fitness Machine service"];
}

- (void)peripheral:(CBPeripheral*)peripheral didDiscoverCharacteristicsForService:(CBService*)service error:(NSError*)error
{
    for (CBCharacteristic* c in service.characteristics)
    {
        NSString* u = c.UUID.UUIDString.uppercaseString;
        if ([u isEqualToString:@"2ACD"] || [u isEqualToString:@"2ADA"])
        {
            [peripheral setNotifyValue:YES forCharacteristic:c];
        }
        else if ([u isEqualToString:@"2AD9"])
        {
            self.controlPoint = c;
            [peripheral setNotifyValue:YES forCharacteristic:c]; // indications carry the command results
        }
        else if ([u isEqualToString:@"2AD4"] || [u isEqualToString:@"2AD5"])
        {
            [peripheral readValueForCharacteristic:c];
        }
    }
    // "Ready" makes the app send Request Control. Writing to the control point before its
    // indications are switched on is an FTMS protocol error, and some consoles answer it by
    // dropping the link, so wait for the subscription to be confirmed. The timer covers a
    // console that never confirms.
    if (self.controlPoint == nil)
    {
        [self sendReady];
    }
    else
    {
        CBPeripheral* current = peripheral;
        dispatch_after(dispatch_time(DISPATCH_TIME_NOW, (int64_t)(3 * NSEC_PER_SEC)), dispatch_get_main_queue(), ^{
            if (self.peripheral == current && current.state == CBPeripheralStateConnected) [self sendReady];
        });
    }
}

- (void)sendReady
{
    if (self.readySent) return;
    self.readySent = YES;
    [self state:[NSString stringWithFormat:@"ready|%@", [self deviceName]]];
}

- (void)peripheral:(CBPeripheral*)peripheral didUpdateNotificationStateForCharacteristic:(CBCharacteristic*)c error:(NSError*)error
{
    if (peripheral != self.peripheral) return;
    if ([c.UUID.UUIDString.uppercaseString isEqualToString:@"2AD9"]) [self sendReady];
}

- (void)peripheral:(CBPeripheral*)peripheral didUpdateValueForCharacteristic:(CBCharacteristic*)c error:(NSError*)error
{
    NSData* data = c.value;
    if (error != nil || data == nil) return;
    const unsigned char* bytes = (const unsigned char*)data.bytes;
    NSMutableString* hex = [NSMutableString stringWithCapacity:data.length * 2 + 5];
    [hex appendFormat:@"%@|", c.UUID.UUIDString.uppercaseString];
    for (NSUInteger i = 0; i < data.length; i++) [hex appendFormat:@"%02X", bytes[i]];
    [self send:@"OnBleData" message:hex];
}

@end

static NSString* TMString(const char* s)
{
    return s != NULL ? [NSString stringWithUTF8String:s] : @"";
}

extern "C" {

void TMBle_Init(const char* receiverObject, const char* nameHint)
{
    TMBle* b = [TMBle shared];
    b.receiver = TMString(receiverObject);
    b.nameHint = TMString(nameHint);
}

void TMBle_Connect()
{
    [[TMBle shared] connect];
}

void TMBle_Disconnect()
{
    [[TMBle shared] disconnect];
}

void TMBle_WriteControlPoint(const char* hex)
{
    NSString* s = TMString(hex);
    NSMutableData* data = [NSMutableData dataWithCapacity:s.length / 2];
    for (NSUInteger i = 0; i + 1 < s.length; i += 2)
    {
        unsigned int byte = 0;
        [[NSScanner scannerWithString:[s substringWithRange:NSMakeRange(i, 2)]] scanHexInt:&byte];
        unsigned char b = (unsigned char)byte;
        [data appendBytes:&b length:1];
    }
    [[TMBle shared] writeControlPoint:data];
}

}

// ---------------------------------------------------------------------------
// Heart-rate strap (service 0x180D, Heart Rate Measurement 0x2A37).
//
// A second, independent link with its own CBCentralManager, so it runs next to
// the treadmill connection above. Reports to the same Unity receiver object:
//   OnHeartState: "scanning" | "connecting|<name>" | "ready|<name>" |
//                 "disconnected|<reason>" | "unauthorized|<reason>" | "unavailable|<reason>"
//   OnHeartData:  "<hex bytes of 2A37>"

@interface TMHeart : NSObject <CBCentralManagerDelegate, CBPeripheralDelegate>
@property(nonatomic, strong) CBCentralManager* central;
@property(nonatomic, strong) CBPeripheral* peripheral;
@property(nonatomic, copy) NSString* receiver;
@property(nonatomic, assign) BOOL wantConnection;
@end

@implementation TMHeart

+ (TMHeart*)shared
{
    static TMHeart* instance = nil;
    static dispatch_once_t once;
    dispatch_once(&once, ^{ instance = [[TMHeart alloc] init]; });
    return instance;
}

+ (CBUUID*)heartService { return [CBUUID UUIDWithString:@"180D"]; }
+ (CBUUID*)measurement { return [CBUUID UUIDWithString:@"2A37"]; }

- (void)state:(NSString*)message
{
    if (self.receiver.length == 0) return;
    UnitySendMessage(self.receiver.UTF8String, "OnHeartState", message.UTF8String);
}

- (NSString*)deviceName
{
    return self.peripheral.name.length > 0 ? self.peripheral.name : @"Heart strap";
}

- (void)connect
{
    self.wantConnection = YES;
    if (self.central == nil)
    {
        self.central = [[CBCentralManager alloc] initWithDelegate:self queue:dispatch_get_main_queue()];
    }
    [self startIfPossible];
}

- (void)startIfPossible
{
    if (!self.wantConnection || self.central == nil) return;
    switch (self.central.state)
    {
        case CBManagerStatePoweredOn:
            break;
        case CBManagerStateUnauthorized:
            [self state:@"unauthorized|Allow Bluetooth for this app in Settings"];
            return;
        case CBManagerStatePoweredOff:
            [self state:@"unavailable|Bluetooth is turned off"];
            return;
        case CBManagerStateUnsupported:
            [self state:@"unavailable|This device has no Bluetooth LE"];
            return;
        default:
            return;
    }

    if (self.peripheral != nil)
    {
        if (self.peripheral.state == CBPeripheralStateConnected || self.peripheral.state == CBPeripheralStateConnecting) return;
        [self.central connectPeripheral:self.peripheral options:nil];
        return;
    }

    // A strap already connected to iOS by another app does not advertise.
    NSArray<CBPeripheral*>* known = [self.central retrieveConnectedPeripheralsWithServices:@[[TMHeart heartService]]];
    if (known.count > 0)
    {
        [self adopt:known.firstObject];
        return;
    }

    [self state:@"scanning"];
    [self.central scanForPeripheralsWithServices:@[[TMHeart heartService]] options:nil];
}

- (void)adopt:(CBPeripheral*)p
{
    [self.central stopScan];
    self.peripheral = p;
    p.delegate = self;
    [self state:[NSString stringWithFormat:@"connecting|%@", [self deviceName]]];
    [self.central connectPeripheral:p options:nil];
}

- (void)disconnect
{
    self.wantConnection = NO;
    [self.central stopScan];
    if (self.peripheral != nil) [self.central cancelPeripheralConnection:self.peripheral];
    self.peripheral = nil;
    [self state:@"disconnected|closed"];
}

- (void)centralManagerDidUpdateState:(CBCentralManager*)central
{
    [self startIfPossible];
}

- (void)centralManager:(CBCentralManager*)central
 didDiscoverPeripheral:(CBPeripheral*)peripheral
     advertisementData:(NSDictionary<NSString*, id>*)ad
                  RSSI:(NSNumber*)RSSI
{
    if (self.peripheral != nil) return;
    [self adopt:peripheral];
}

- (void)centralManager:(CBCentralManager*)central didConnectPeripheral:(CBPeripheral*)peripheral
{
    [peripheral discoverServices:@[[TMHeart heartService]]];
}

- (void)centralManager:(CBCentralManager*)central didFailToConnectPeripheral:(CBPeripheral*)peripheral error:(NSError*)error
{
    [self state:[NSString stringWithFormat:@"disconnected|%@", error.localizedDescription ?: @"could not connect"]];
    if (self.wantConnection) [self.central connectPeripheral:peripheral options:nil];
}

- (void)centralManager:(CBCentralManager*)central didDisconnectPeripheral:(CBPeripheral*)peripheral error:(NSError*)error
{
    if (peripheral != self.peripheral) return;
    [self state:[NSString stringWithFormat:@"disconnected|%@", error.localizedDescription ?: @"link closed"]];
    // A pending connect has no timeout: iOS reconnects when the strap is worn again.
    if (self.wantConnection) [self.central connectPeripheral:peripheral options:nil];
}

- (void)peripheral:(CBPeripheral*)peripheral didDiscoverServices:(NSError*)error
{
    for (CBService* s in peripheral.services)
    {
        if ([s.UUID isEqual:[TMHeart heartService]])
        {
            [peripheral discoverCharacteristics:@[[TMHeart measurement]] forService:s];
        }
    }
}

- (void)peripheral:(CBPeripheral*)peripheral didDiscoverCharacteristicsForService:(CBService*)service error:(NSError*)error
{
    for (CBCharacteristic* c in service.characteristics)
    {
        if ([c.UUID isEqual:[TMHeart measurement]])
        {
            [peripheral setNotifyValue:YES forCharacteristic:c];
            [self state:[NSString stringWithFormat:@"ready|%@", [self deviceName]]];
        }
    }
}

- (void)peripheral:(CBPeripheral*)peripheral didUpdateValueForCharacteristic:(CBCharacteristic*)c error:(NSError*)error
{
    NSData* data = c.value;
    if (error != nil || data == nil || self.receiver.length == 0) return;
    const unsigned char* bytes = (const unsigned char*)data.bytes;
    NSMutableString* hex = [NSMutableString stringWithCapacity:data.length * 2];
    for (NSUInteger i = 0; i < data.length; i++) [hex appendFormat:@"%02X", bytes[i]];
    UnitySendMessage(self.receiver.UTF8String, "OnHeartData", hex.UTF8String);
}

@end

extern "C" {

void TMHeart_Connect(const char* receiverObject)
{
    TMHeart* h = [TMHeart shared];
    h.receiver = TMString(receiverObject);
    [h connect];
}

void TMHeart_Disconnect()
{
    [[TMHeart shared] disconnect];
}

}
