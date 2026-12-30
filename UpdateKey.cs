namespace DesktopDragon3D
{
    // Public half of the release signing key. Installed apps only accept updates signed with the
    // matching private key, so changing this cuts off everyone who runs an older version.
    internal static class UpdateKey
    {
        public const string PublicXml = "<RSAKeyValue><Modulus>sMRxC1Ff4MaCfFrBMhCnbzIuy5/CNmk3iHRHikyJR+Kj+YU+FqmfZYNqboVKHsjn8wmly1ROK5KkT1wLq7VKA7OwxiSH4x1sTrRA5c/s76Sy1uq4mXB3a/KzEKzSsnQtEQ+B0IYkZLLqDjgdMXvZZ4Jr3p8GWM/+FM1+9i56xUdhxYc3cUKNsUgmEY7FzWetjfmsjjKILFn1RLIRFMNCyiAUS3xyHLE0Eet3S2ivaBRDjaj9l2cQ9xa2UrUaEDB3h/G1AwIJpRBuad2mPJzi230Ie5cdj8na3g5+ezG2Wl8/WUm3EjMsowYZHl4ZFiKjUY7Z/DS3Zq/DdnLrgxI1CoZlCOBmgZ+Mod/tNBt7ChKReNeKVotDFXt7S2qfAUkzCUYvpz3e28XL4KDViMUISPa9bx7ynXRIhc5joHTF0v4o0g7ILGNjbRDu92i3pcazHTGauG8RDrsqE1ZEEVJ67W48q+YksYxSxk6J4G2yXSTEBLqRqSpH/8N60EVKHrd1</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
    }
}