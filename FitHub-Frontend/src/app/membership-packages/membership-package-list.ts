import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService } from '../auth/auth.service';
import { DecimalPipe } from '@angular/common';

import { MembershipPackage } from './membership-package';
import { MembershipPackageService } from './membership-package.service';
import { FaceDescriptorService } from '../receptionist/face-descriptor.service';

@Component({
  selector: 'app-membership-package-list',
  imports: [ReactiveFormsModule, DecimalPipe],
  templateUrl: './membership-package-list.html',
  styleUrl: './membership-package-list.css'
})
export class MembershipPackageList implements OnInit {
  private service = inject(MembershipPackageService);
  private faceDescriptorService = inject(FaceDescriptorService);
  private fb = inject(FormBuilder);

  protected readonly auth = inject(AuthService);
  protected readonly showFaceIdReminder = signal(false);
  protected readonly packages = signal<MembershipPackage[]>([]);
  protected readonly isLoading = signal(true);
  protected readonly errorMessage = signal('');

  protected readonly isSaving = signal(false);
  protected readonly submitted = signal(false);
  protected readonly formError = signal('');
  protected readonly fieldErrors = signal<Partial<Record<string, string[]>>>({});

  protected readonly form = this.fb.group({
    name: this.fb.nonNullable.control('', Validators.required),
    durationInMonths: this.fb.control<number | null>(null, [
      Validators.required,
      Validators.pattern(/^\d+$/)
    ]),
    price: this.fb.control<number | null>(null, Validators.required)
  });

  ngOnInit() {
    this.loadPackages();
    if (this.auth.isCustomer()) {
      this.faceDescriptorService.getMyFaceStatus().subscribe({
        next: status => {
          this.showFaceIdReminder.set(status.hasActiveMembership && !status.hasFaceRegistered);
        },
        error: () => {
          this.showFaceIdReminder.set(false);
        }
      });
    }
  }

  addPackage() {
    this.submitted.set(true);
    this.formError.set('');
    this.fieldErrors.set({});

    const { name, durationInMonths, price } = this.form.getRawValue();

    if (this.form.invalid || durationInMonths === null || price === null) {
      return;
    }

    this.isSaving.set(true);

    this.service.create({ name, durationInMonths, price }).subscribe({
      next: () => {
        this.form.reset();
        this.submitted.set(false);
        this.isSaving.set(false);
        this.loadPackages();
      },
      error: (response: HttpErrorResponse) => {
        const problem = response.error;

        if (problem?.errors) {
          this.fieldErrors.set(problem.errors);
          this.formError.set('Please check your details.');
        } else {
          this.formError.set(
            problem?.detail ?? "We couldn't add the package. Please try again."
          );
        }

        this.isSaving.set(false);
      }
    });
  }

  private loadPackages() {
    this.service.getActive().subscribe({
      next: packages => {
        this.packages.set(packages);
        this.errorMessage.set('');
        this.isLoading.set(false);
      },
      error: () => {
        this.errorMessage.set("We couldn't load the packages. Please try again.");
        this.isLoading.set(false);
      }
    });
  }
}
