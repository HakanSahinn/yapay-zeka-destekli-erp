import unittest
from uuid import uuid4
from main import create_app


class ConfigurationChecks(unittest.TestCase):
    def test_missing_tenant_secrets_fail_closed(self):
        with self.assertRaises(RuntimeError):
            create_app(repository=object(),tenant_keys={})

    def test_short_secrets_rejected(self):
        with self.assertRaises(RuntimeError):
            create_app(repository=object(),tenant_keys={str(uuid4()):"short"})

    def test_shared_tenant_keys_rejected(self):
        with self.assertRaises(RuntimeError):
            create_app(repository=object(),tenant_keys={str(uuid4()):"x"*32,str(uuid4()):"x"*32})


if __name__=="__main__": unittest.main()
