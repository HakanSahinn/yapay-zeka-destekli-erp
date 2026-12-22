import hmac
import json
import logging
import os
import threading
import re
import time
from starlette.responses import JSONResponse
from typing import Annotated
from uuid import UUID
import pyodbc
from fastapi import FastAPI, Header, HTTPException, Depends
from Demand_Forecasting import forecast
from repository import SalesRepository, ProductNotFound


def create_app(repository=None, tenant_keys=None, busy_timeout=20):
    """busy_timeout: eğitim sırası dolu olduğunda bir isteğin bekleyeceği en uzun süre (saniye)."""
    keys = tenant_keys if tenant_keys is not None else json.loads(os.environ.get("ERP_AI_TENANT_KEYS", "{}"))
    keys = {UUID(k): v for k, v in keys.items()}
    if not keys or any(not isinstance(v, str) or len(v) < 32 for v in keys.values()):
        raise RuntimeError("Configure per-tenant ERP_AI_TENANT_KEYS secrets of at least 32 characters")
    if len(set(keys.values())) != len(keys):
        raise RuntimeError("Each tenant must have a distinct key")
    repo = repository or SalesRepository(os.environ["ERP_AI_CONNECTION_STRING"])
    app = FastAPI(title="ERP Demand Forecast", version="1.0", docs_url=None, redoc_url=None, openapi_url=None)
    gate = threading.Lock()
    observation=logging.getLogger('erp.ai.observation')
    if not observation.handlers:
        handler=logging.StreamHandler();handler.setFormatter(logging.Formatter('%(message)s'));observation.addHandler(handler)
    observation.setLevel(logging.INFO);observation.propagate=False

    @app.middleware('http')
    async def observe(request,call_next):
        started=time.perf_counter();response=await call_next(request)
        parent=request.headers.get('traceparent','')
        trace=parent.split('-')[1] if re.fullmatch(r'00-[0-9a-f]{32}-[0-9a-f]{16}-[0-9a-f]{2}',parent) else None
        route=getattr(request.scope.get('route'),'path','unmatched')
        observation.info(json.dumps({'event':'http','route':route,'method':request.method,'status':response.status_code,'elapsed_ms':round((time.perf_counter()-started)*1000,3),'trace_id':trace}))
        return response

    @app.get('/health/ready')
    def ready():
        try:
            repo.readiness()
            return {'status':'ready'}
        except Exception:
            return JSONResponse({'status':'unavailable'},status_code=503)

    def authenticate(x_tenant_id: Annotated[UUID, Header()], authorization: Annotated[str | None, Header()] = None):
        expected = keys.get(x_tenant_id)
        supplied = (authorization or "").removeprefix("Bearer ")
        if expected is None or not authorization or not authorization.startswith("Bearer ") or not hmac.compare_digest(supplied.encode(), expected.encode()):
            raise HTTPException(401, "Invalid service credentials")
        return x_tenant_id

    @app.get("/health/live")
    def health():
        return {"status": "alive"}

    @app.get("/v1/forecast/{product_id}")
    def get_forecast(product_id: UUID, tenant_id: UUID = Depends(authenticate)):
        # Eğitim işlemciyi doldurduğu için istekler sırayla çalışır; aynı anda gelen kullanıcı kısa süre bekler.
        if not gate.acquire(timeout=busy_timeout):
            raise HTTPException(503, "Forecast worker busy; retry later", headers={"Retry-After": "5"})
        try:
            result = forecast(repo.load(tenant_id, product_id))
            return {"tenant_id": str(tenant_id), "product_id": str(product_id), **result}
        except ProductNotFound:
            raise HTTPException(404, "Product not found")
        except ValueError as ex:
            raise HTTPException(422, str(ex))
        except pyodbc.Error:
            logging.exception("Forecast database unavailable")
            raise HTTPException(503, "Sales data unavailable")
        except Exception:
            logging.exception("Forecast failed")
            raise HTTPException(500, "Forecast failed")
        finally:
            gate.release()

    return app


